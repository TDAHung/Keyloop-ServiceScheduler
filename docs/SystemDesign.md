# Unified Service Scheduler: System Design

The Unified Service Scheduler lets a customer book a service appointment for their vehicle at a dealership. A booking succeeds only if two resources are free for the whole appointment: a **service bay** and a **technician who is qualified** for that type of service. When both are free, the system saves a confirmed appointment that links the customer, the vehicle, the technician and the bay.

The hardest part is making sure that two customers can never be given the same bay or technician at the same time, even when they click "Book" at the same moment and the API runs on several servers. The design solves this inside the database: PostgreSQL refuses to store two overlapping confirmed appointments for the same bay, technician or vehicle.

**Contents**

1. [Architecture diagram](#1-architecture-diagram)
2. [Components and their roles](#2-components-and-their-roles)
3. [Data flow](#3-data-flow)
4. [Technologies and why I chose them](#4-technologies-and-why-i-chose-them)
5. [Observability strategy](#5-observability-strategy)
6. [How I used GenAI in the design phase](#6-how-i-used-genai-in-the-design-phase)

---

## 1. Architecture diagram

Read the diagram from top to bottom: it follows a request from the client, through the API gateway and the API service, down to the database. The API service sends its logs, metrics and traces to the observability stack on the right.

```mermaid
---
config:
  flowchart:
    subGraphTitleMargin:
      top: 4
      bottom: 24
---
flowchart TB
    Client["Client stub<br/>Swagger UI · .http · cURL"]
    GW["API Gateway (external)<br/>auth · versioning /v1.0.1/api/… → /api/…"]

    subgraph Host["ServiceScheduler.Api (stateless, scales out)"]
        direction TB
        MW["Middleware<br/>X-Trace-Id · request log · timeouts · ApiResponse errors"]
        CTRL["Controllers (unversioned)<br/>Appointments · Availability"]
        subgraph App["Application"]
            direction TB
            BOOK["BookAppointment<br/>Handler"]
            AVQ["GetAvailability<br/>Query"]
            IDEM["Idempotency<br/>Guard"]
            VAL["Validators"]
        end
        subgraph Dom["Domain · no dependencies"]
            direction TB
            TS["TimeSlot<br/>overlap rule"]
            CALC["Availability<br/>Calculator"]
            ALLOC["Allocation<br/>Policy"]
        end
        subgraph Infra["Infrastructure"]
            direction TB
            DB["SchedulerDbContext<br/>EF Core 10"]
            WR["AppointmentWriter<br/>23P01 → error code"]
            SEED["Migrations<br/>+ seed"]
            JOB["Idempotency<br/>cleanup job"]
        end
        MW --> CTRL --> App
        App --> Dom
        App --> Infra
    end

    PG[("PostgreSQL 17<br/>exclusion constraints<br/>tstzrange '[)'")]

    subgraph Obs["Observability"]
        direction TB
        COL["OTel Collector"]
        TEMPO[("Tempo<br/>traces")]
        PROM[("Prometheus<br/>metrics")]
        LOKI[("Loki<br/>logs")]
        GRAF["Grafana"]
        COL -->|"OTLP"| TEMPO
        COL -.->|"scraped"| PROM
        TEMPO --> GRAF
        PROM --> GRAF
        LOKI --> GRAF
    end

    Client -->|"HTTPS JSON · Idempotency-Key<br/>traceparent / X-Trace-Id"| GW
    GW -->|"/api/… · X-Forwarded-Prefix"| MW
    Infra -->|"Npgsql pool"| PG
    Host -. "OTLP traces + metrics · Serilog logs" .-> Obs

    classDef api fill:#dae8fc,stroke:#6c8ebf,color:#1a1a1a
    classDef domain fill:#d5e8d4,stroke:#82b366,color:#1a1a1a
    classDef data fill:#fff2cc,stroke:#d6b656,color:#1a1a1a
    classDef obs fill:#f5f5f5,stroke:#999999,color:#1a1a1a
    classDef client fill:#e1d5e7,stroke:#9673a6,color:#1a1a1a
    class MW,CTRL,BOOK,AVQ,IDEM,VAL,DB,WR,SEED,JOB api
    class TS,CALC,ALLOC domain
    class PG data
    class COL,TEMPO,PROM,LOKI,GRAF obs
    class Client,GW client
```

**Colour key:** purple is outside the service, blue is the API service, green is the business rules, yellow is the database, and grey is observability.

The editable sources for all diagrams are in [`docs/`](.):

| Diagram | File | How to open it |
|---|---|---|
| Architecture (above) | [diagrams/architecture.mmd](diagrams/architecture.mmd) | GitHub, VS Code, or mermaid.live |
| Database schema | [diagrams/database.dbml](diagrams/database.dbml) | dbdiagram.io → Import → DBML |
| Booking flow | [diagrams/booking-flow.drawio](diagrams/booking-flow.drawio) | app.diagrams.net → Open from → Device |
| API contract | [api/openapi.yaml](api/openapi.yaml) | Swagger UI at `/swagger` on the running service, or editor.swagger.io |

---

## 2. Components and their roles

### Outside the service

| Component | Role |
|---|---|
| **Client stub** | Stands in for the customer-facing app. Testers call the API through Swagger UI, a `.http` file, or cURL. |
| **API Gateway** | Handles authentication and API versioning. It publishes the public versioned path (for example `/v1.0.1/api/appointments`) and forwards the request to the service's unversioned route (`/api/appointments`). The service itself contains no version numbers. |

### Inside the API service

The service is one ASP.NET Core application. It keeps no state in memory between requests, so more copies can be started behind the gateway when load grows.

| Component | Role |
|---|---|
| **Middleware** | Runs on every request before the controller. It sets the `X-Trace-Id` response header, writes one log line per request, stops requests that take longer than 10 seconds, and turns any unexpected error into a standard `ApiResponse` error body without exposing internal details. |
| **Controllers** | Receive HTTP requests for appointments and availability, check the input format, call the right handler, and turn its `ServiceResponse` into an `ApiResponse` and an HTTP status code (see 3.8). |
| **ServiceResponse** | The Result pattern used by the service layer. Every handler returns a `ServiceResponse<T>`: either success with the data, or failure with an error code. Expected outcomes such as "no bay free" are returned, not thrown, so the handler never deals with HTTP. It is the one place that decides the result code, the message and the HTTP status. |
| **ApiResponse** | The single JSON envelope for every response body, success or error: `Success`, `Code`, `Message`, `DetailMessage` and `Data`. It only carries the result to the client and has no logic of its own; it is produced from a `ServiceResponse`. |
| **BookAppointment handler** | Runs the booking: checks the business rules, finds a free bay and a free qualified technician, and saves the appointment in one database transaction. If another booking takes the slot first, it tries again with what is still free. |
| **GetAvailability query** | Works out which start times are free for a dealership, service type and day. The answer is a guide only; it does not hold the slot. |
| **Idempotency guard** | Makes a retried request safe. If the client sends the same `Idempotency-Key` twice, the second call gets the first call's result instead of creating a second appointment. |
| **Validators** | Check the shape of the input: required fields, ID formats, and that the start time includes a time-zone offset. |
| **Domain** | Holds the business rules as plain C# with no database or framework code: when two time slots overlap, how free start times are calculated, which bay and technician to pick, and the dealership's opening hours. |
| **Infrastructure** | Everything that talks to PostgreSQL: table mappings, database migrations, seed data, turning database errors into clear booking results, and a background job that deletes expired idempotency keys every hour. |

The code is split into projects so that the compiler stops one layer from reaching into another:

```
Src/
  ModelContracts/                   Shared response contracts: ApiResponse, ServiceResponse, result codes.
  ServiceScheduler.Domain/          Business rules. No external packages.
  ServiceScheduler.Application/     Booking and availability use cases, validators, DTOs.
  ServiceScheduler.Infrastructure/  EF Core, migrations, seed data, PostgreSQL error handling.
  ServiceScheduler.Api/             Startup, controllers, middleware, logging and telemetry setup.
Tests/
  ServiceScheduler.Domain.Tests/            Fast tests of the business rules, no database.
  ServiceScheduler.Api.IntegrationTests/    Full API tests against a real PostgreSQL in Docker.
```

### Database

| Component | Role |
|---|---|
| **PostgreSQL 17** | Stores dealerships, service bays, technicians and their skills, service types, customers, vehicles, appointments and idempotency keys. It is also the final guard against double booking (see below). |

The rule "no two confirmed appointments may overlap for the same bay, technician or vehicle" is written into the database as three **exclusion constraints**. If two requests try to save overlapping appointments, PostgreSQL accepts the first and rejects the second, no matter how many API servers are running. Appointments that touch end-to-start (09:00–10:00 then 10:00–11:00) are allowed.

Each appointment has a **status**, stored as an enum:

| Status | Meaning |
|---|---|
| `Unknown` | The status was never set. It exists only because C# enums default to `0`. The database refuses to store it, so a coding mistake cannot create an appointment that looks booked but does not hold its slot. |
| `Confirmed` | A booked appointment. It holds its bay, technician and vehicle for its time slot. |
| `Cancelled` | Kept for history. It no longer holds the slot. (Cancelling is not part of this version.) |

The full schema, with every column and key, is in [database.dbml](diagrams/database.dbml).

### Observability

| Component | Role |
|---|---|
| **OpenTelemetry Collector** | Receives traces and metrics from the API and passes them on: traces to Tempo, metrics to Prometheus. The API only knows about the collector. |
| **Tempo** | Stores traces, so a single request can be followed step by step. |
| **Prometheus** | Stores metrics such as booking counts, conflicts and response times. |
| **Loki** | Stores the structured application logs. |
| **Grafana** | One screen over all three. From a log line you can jump to its trace, and from a slow request on a chart you can jump to an example trace. |

---

## 3. Data flow

### 3.1 The API

| Request | What it does | Success response |
|---|---|---|
| `POST /api/appointments` | Books an appointment. The system picks the bay and technician. | `201 Created`, with the new appointment and its address in the `Location` header |
| `GET /api/appointments/{Id}` | Returns one appointment. | `200 OK` |
| `GET /api/availability?DealershipId=…&ServiceTypeId=…&Date=YYYY-MM-DD` | Lists free start times for one day, in the dealership's local time. | `200 OK` |

All JSON property names and query parameters use **PascalCase**, the .NET naming style, exactly as the C# properties are declared (`DealershipId`, `StartTime`). Enum values are sent as their names (`"Confirmed"`).

A booking request and its response look like this:

```http
POST /api/appointments
Idempotency-Key: 7d0f1c1e-3c55-4b1f-9a51-0b5c2a4e9f10
Content-Type: application/json

{ "DealershipId": "…", "CustomerId": "…", "VehicleId": "…",
  "ServiceTypeId": "…", "StartTime": "2027-01-11T09:00:00Z" }
```

```http
HTTP/1.1 201 Created
Location: /api/appointments/0193f2a4-…
X-Trace-Id: 4bf92f3577b34da6a3ce929d0e0e4736

{ "Message": "Resource created successfully.", "DetailMessage": "", "Success": true, "Code": 2,
  "Data": { "Id": "0193f2a4-…", "Status": "Confirmed",
            "StartTime": "2027-01-11T09:00:00Z", "EndTime": "2027-01-11T10:30:00Z",
            "Technician": { "Id": "…", "Name": "Alex Morgan" },
            "ServiceBay": { "Id": "…", "Name": "Bay 2" }, … } }
```

The client sends only the start time. The server works out the end time from the service type's duration, so a client cannot shorten a job to fit it into a gap.

The full contract, with every header, field, error and example, is in [openapi.yaml](api/openapi.yaml).

### 3.2 Booking an appointment: the normal path

[booking-flow.drawio](diagrams/booking-flow.drawio) shows every branch of the booking flow on one page. The steps are:

1. The client sends `POST /api/appointments` through the gateway.
2. The middleware gives the request a trace ID and starts its timer.
3. The controller checks the input format. A bad format returns `400 Bad Request`.
4. The handler loads the dealership, service type, customer and vehicle, and checks the business rules (listed in 3.9). A broken rule returns `422 Unprocessable Entity`.
5. The handler opens a database transaction.
6. If the request has an `Idempotency-Key`, the key is saved in the same transaction (see 3.4).
7. The handler finds the bays and qualified technicians that are free for the whole time slot, and picks one of each.
8. The appointment is saved with status `Confirmed`, and the transaction is committed.
9. The handler returns a successful `ServiceResponse`. The controller turns it into an `ApiResponse` (see 3.8), and the client receives `201 Created` with the appointment in `Data`.

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant API as Controller + Middleware
    participant H as Booking handler
    participant DB as PostgreSQL

    C->>API: POST /api/appointments
    API->>API: Assign trace ID, check input format
    API->>H: Book appointment
    H->>DB: Load dealership, service type, customer, vehicle
    H->>H: Check business rules
    H->>DB: BEGIN transaction
    H->>DB: Save idempotency key (if sent)
    H->>DB: Find free bays and free qualified technicians
    H->>H: Pick one bay and one technician
    H->>DB: Save appointment (Confirmed)
    H->>DB: COMMIT
    API-->>C: 201 Created + Location + X-Trace-Id
```

### 3.3 Two people booking the same slot at the same time

Both requests may see the same bay as free, because neither has saved yet. Both then try to save. PostgreSQL lets the first one through and rejects the second because it would overlap.

The handler does not give up straight away. It waits a few milliseconds, looks again at what is still free, and tries another bay or technician. It tries up to three times. If nothing is free by then, the client gets `409 Conflict` with an error `Code` it can act on, such as `1300 NoBayAvailable`.

```mermaid
sequenceDiagram
    autonumber
    participant A as Request A
    participant B as Request B
    participant DB as PostgreSQL

    A->>DB: Find free bays → Bay 1 is free
    B->>DB: Find free bays → Bay 1 is free (A has not saved yet)
    A->>DB: Save appointment in Bay 1
    B->>DB: Save appointment in Bay 1
    Note over B,DB: B waits until A finishes
    A->>DB: COMMIT ✔
    DB-->>B: Rejected: overlaps A's appointment
    B->>B: Wait briefly, look again (now sees A's booking)
    alt Another bay and technician are free
        B->>DB: Save appointment in Bay 2 · COMMIT ✔ → 201
    else Nothing free after 3 tries
        B-->>B: 409 Conflict, Code 1300 NoBayAvailable
    end
```

If the database has a short-lived problem (a lost connection or a deadlock), the whole transaction is retried automatically, up to three times. If the problem lasts, the client gets `503 Service Unavailable` with a `Retry-After` header.

### 3.4 Retrying a request safely

A client may send the same booking twice, for example because the network dropped the first response. To make this safe, the client can send an `Idempotency-Key` header with a unique value.

- **First call:** the key is saved in the same transaction as the appointment, together with a fingerprint of the request body. Either both are saved or neither is.
- **Same key, same body:** the client gets the original appointment again with `201`, `Code` `5` (Replayed) and the header `Idempotent-Replayed: true`. No second appointment is created.
- **Same key, different body:** the client gets `422` with `Code` `1408` (IdempotencyKeyReused), because the key has been reused for a different request.
- **Same key while the first call is still running:** the second call waits up to 3 seconds for the first to finish, then returns its result. If the first is still running, it returns `409` with `Code` `1304` (IdempotencyKeyInProgress).

Keys are kept for 24 hours. Only successful bookings are stored, so a request that failed can simply be sent again.

Even without a key, the same vehicle cannot be booked twice for overlapping times: the database rejects it and the client gets `409` with `Code` `1302` (VehicleAlreadyBooked).

### 3.5 When the client gives up or the request times out

Every database call receives the request's cancellation signal, so work stops as soon as the client disconnects or the 10-second limit is reached.

| When it happens | Result |
|---|---|
| Before the transaction is committed | Nothing is saved. The client can safely try again. |
| During or after the commit | The commit is always allowed to finish, so the booking is never left half-saved. If the client retries with the same key, it gets the saved booking back. |

### 3.6 Checking availability

`GET /api/availability` loads the dealership's bays, its technicians who are qualified for the service type, and the confirmed appointments for that day. The domain code then works out every 15-minute start time where at least one bay and one qualified technician are free for the full duration. Nothing is written to the database, and nothing is held: another customer may still book the time before this one does.

### 3.7 Responses the client can receive

Every response body, success or error, is the same `ApiResponse` envelope. The HTTP status is decided by its `Code`:

| HTTP status | `Code` | When |
|---|---|---|
| `201 Created` | `2` Created, `5` Replayed | The appointment was booked, or replayed from an earlier identical request. |
| `200 OK` | `0` Success, `1` SuccessNoRecords | An appointment or availability was returned. `1` means the list is empty, for example no free slots that day. |
| `400 Bad Request` | `1002` ValidationFailed | The input is badly formed, for example a missing field or a start time without a time-zone offset. `DetailMessage` names the field. |
| `404 Not Found` | `1003` NotFound | No appointment has that ID. |
| `409 Conflict` | `1300`–`1304` | The slot is taken right now: `1300` NoBayAvailable, `1301` NoQualifiedTechnicianAvailable, `1302` VehicleAlreadyBooked, `1303` SlotContended, `1304` IdempotencyKeyInProgress. Another time, or a later retry, may work. |
| `422 Unprocessable Entity` | `1400`–`1408` | The request breaks a booking rule and can never succeed as sent, for example `1404` StartTimeInPast, `1407` OutsideOpeningHours, `1403` NoQualifiedTechnician, `1408` IdempotencyKeyReused. |
| `503 Service Unavailable` | `1101` DatabaseUnavailable, `1009` RequestTimedOut | The database is not reachable, or the request took longer than 10 seconds. Safe to retry. |
| `500 Internal Server Error` | `1000`, `1001`, `1100`, `1102`, `1200`, `1201` | An unexpected error. Outside Development, `DetailMessage` is empty so no internal details are exposed. |

The trace ID is not part of the body; it is always in the `X-Trace-Id` response header. The full list of codes is in [openapi.yaml](api/openapi.yaml) under `ApiResponseCode`.

### 3.8 From service result to HTTP response (Result pattern)

Expected outcomes, such as "no bay is free" or "the start time is in the past", are normal results, not errors in the code. So the service layer does not throw exceptions for them. It returns a `ServiceResponse<T>`. The `ServiceResponse` knows its result code and its HTTP status, and it produces the `ApiResponse<T>` body, so the controller sends both in one line.

```mermaid
flowchart LR
    H["Booking handler<br/>returns ServiceResponse&lt;AppointmentDto&gt;"]
    M["ServiceResponse.ToApiResponse()<br/>builds the body: Success, Code,<br/>Message, DetailMessage, Data"]
    S["ServiceResponse.HttpStatusCode<br/>2 → 201 · 1300–1399 → 409<br/>1400–1499 → 422 · …"]
    R["HTTP response<br/>status + ApiResponse body<br/>+ X-Trace-Id header"]
    E["Unexpected exception"]
    X["ExceptionErrorCodeMapper<br/>Npgsql / EF / cancellation → Code"]
    H --> M --> R
    H --> S --> R
    E --> X --> H
```

| Type | Project · used by | What it holds |
|---|---|---|
| `ServiceResponse<T>` | ModelContracts · returned by services | `Success`, `Data`, `SuccessCode` or `ErrorCode`, an optional custom `Message`, `DetailMessage`, and the `Exception` if there was one. Created with `SetSuccess`, `SetError` or `SetException`. `Map` turns an entity into a DTO, and `BindAsync` runs the next step only if the previous one succeeded. `HttpStatusCode` gives the status for its code, and `ToApiResponse` builds the response body. All the logic is here. |
| `ApiResponse<T>` | ModelContracts · sent by controllers | The JSON body and nothing else: `Message`, `DetailMessage`, `Success`, `Code`, `Data`. It has no logic and no `Exception`, so an exception can never be sent to the client by mistake. |
| `ApiResponseSuccessCode`, `ApiResponseErrorCode` | ModelContracts | The codes, each with a `[Description]` that becomes the `Message`. Errors are grouped by hundreds, and each group maps to one HTTP status. |
| `ExceptionErrorCodeMapper` | ModelContracts | Turns an unexpected exception into a code, for example a lost PostgreSQL connection into `1101` DatabaseUnavailable. Used by `ServiceResponse`, so every service classifies failures the same way. |

For a booking, the result travels back like this:

1. The booking handler checks the booking rules. If one is broken, for example the start time is in the past, it returns a failed `ServiceResponse` with code `1404` StartTimeInPast. Nothing is thrown.
2. If no bay or qualified technician is free, it returns a failed `ServiceResponse` with code `1300` NoBayAvailable.
3. If the appointment is saved, it returns a successful `ServiceResponse` with the appointment as `Data` and code `2` Created.
4. The controller sends the `ServiceResponse`'s `HttpStatusCode` as the response status and its `ToApiResponse()` as the body. `ToApiResponse()` fills `Success`, `Code`, `Message`, `DetailMessage` and `Data`: the message is the description of the code, and a plain success with an empty list is reported as code `1` SuccessNoRecords. For a `201` the controller also sets the `Location` header to `/api/appointments/{Id}`.

The controller holds no `if`/`else` logic for outcomes, so every endpoint maps results to HTTP in the same way.

Input-format errors found by ASP.NET Core before the controller runs, and any exception that escapes a controller, are also returned as an `ApiResponse` (`1002` and `5xx` codes), so the client only ever has to handle one body shape.

`ApiResponse`, `ServiceResponse`, the codes and the exception mapper live in their own project, [ModelContracts](../Src/ModelContracts/Common/). It has no ASP.NET Core dependency, so the Application and API layers can both reference it. `ApiResponse` is only the shape of the JSON body; everything that decides a result lives in `ServiceResponse`, so the two never disagree and the API project needs no mapping code of its own.

### 3.9 Booking rules

| Topic | Rule |
|---|---|
| Time | Times must include a time-zone offset. They are stored in UTC. Opening hours are checked in the dealership's own time zone, so daylight-saving changes are handled. |
| Overlap | Two appointments overlap if one starts before the other ends. Back-to-back appointments do not overlap. |
| Duration | Each service type has a fixed duration. There is no gap between jobs. |
| Start time | Must be on a 15-minute boundary, in the future, no more than 90 days ahead, and the whole appointment must fit within opening hours on one day. |
| Technicians | A technician can do a service type only if they have that skill. Technicians work the dealership's opening hours. |
| Bays | Any active bay can be used for any service type. |
| Choosing a bay and technician | The technician with the fewest booked minutes that day is chosen first, so work is spread evenly. The bay with the lowest ID is chosen, since bays are interchangeable. |
| Customers and vehicles | They are created in advance by seed data. The vehicle must belong to the customer. |
| Security | Authentication is done by the gateway and is out of scope for this service. |

### 3.10 Security along the data flow

This service books appointments and returns customer and vehicle details, so it must protect that data, reject harmful input, and never let a fault expose internal details. Authentication is done by the API gateway; everything else in this section is the service's own responsibility.

The design was reviewed against the [OWASP API Security Top 10](https://owasp.org/API-Security/). These are the risks that apply to this service:

| Risk (OWASP) | Where it applies here | How it is handled |
|---|---|---|
| **API1** Broken object level authorization | `GET /api/appointments/{Id}` returns customer and vehicle details to anyone who knows the ID. | The gateway authenticates every caller, and the service is not reachable except through it. Before production, the service also checks that the caller is allowed to see that appointment. Appointment IDs are UUIDv7, which are hard to guess but reveal when the appointment was created, so they are not treated as a secret. |
| **API3** Broken object property level authorization | Responses could include more data than the client needs. | Responses are built from DTOs, never from database entities. Only the fields in the API contract are returned. Clients cannot set server-owned fields such as `EndTime`, `Status`, the bay or the technician. |
| **API4** Unrestricted resource consumption | A flood of booking requests could overload the database. | Each request is stopped after 10 seconds, the request body has a size limit, and the database lock wait is capped at 3 seconds. Rate limiting per client is done at the gateway. |
| **API8** Security misconfiguration | Development settings could reach a real environment, or errors could expose internals. | Swagger UI and the OpenAPI document are only served in Development. Unexpected errors return an empty `DetailMessage` outside Development. The Development-only settings in Docker Compose (Grafana anonymous admin, PostgreSQL published on port 5432, default passwords) are for local use only. |
| **API9** Improper inventory management | Old or undocumented endpoints stay exposed. | Every endpoint is in `openapi.yaml`, and the gateway only routes the versions it publishes. |
| **Injection** | Text and IDs from the request reach SQL queries. | All database access goes through EF Core, which sends values as parameters. IDs are bound as GUIDs, so any other text is rejected before it reaches the database. |
| **Data exposure in logs** | Personal data could end up in log files. | Logs contain IDs only, never names, emails, phone numbers, VINs or request bodies. |

---

## 4. Technologies and why I chose them

| Technology | Used for | Why |
|---|---|---|
| **.NET 10 and ASP.NET Core** (controllers) | The API service | Already set up in the project. Long-term support release. Has built-in error responses, request timeouts, OpenAPI support and a testable clock. |
| **PostgreSQL 17** | The database | Its exclusion constraints can enforce "no overlapping bookings" directly in the database. This gives a strong guarantee with very little application code, and it keeps working when the API runs on several servers. |
| **Entity Framework Core 10 with Npgsql** | Database access and migrations | Quick to write and maintain for this kind of data. Retries short-lived database errors automatically. Raw SQL is used only for the exclusion constraints. |
| **UUIDv7** | Appointment IDs | Unique without asking the database, safe to show to clients, and time-ordered so the database index stays efficient. |
| **FluentValidation** | Checking input format | Keeps input checks in small, readable classes, separate from the business rules. |
| **Hand-written mapping** | Turning database objects into API responses | There are only a few response types, so simple mapping methods are clearer than a mapping library and are checked by the compiler. |
| **Result pattern** (`ServiceResponse<T>` and `ApiResponse<T>`) | Returning outcomes from services and building every response body | Expected outcomes such as "slot taken" are returned as values, not thrown, which is cheaper and easier to follow. One envelope and one list of numeric codes means a client handles a single body shape and can branch on `Code`. |
| **System.Text.Json with PascalCase** | JSON in and out | Built into .NET. Property names are kept exactly as declared in C# (PascalCase), matching .NET naming, and enums are sent as their names. |
| **Serilog** | Structured logging | Writes logs as JSON with named fields, which makes them easy to search. It adds the trace ID to every log line automatically. |
| **OpenTelemetry** | Traces and metrics | A vendor-neutral standard, so the monitoring tools can be changed without changing the code. |
| **OpenTelemetry Collector, Tempo, Prometheus, Loki, Grafana** | Storing and viewing telemetry | Free, open-source tools that run locally in Docker. Grafana links logs, metrics and traces together. |
| **Docker Compose** | Running everything locally | One command starts the API, the database and the full monitoring stack. |
| **OpenAPI and Swagger UI** | API documentation and a simple client | Generated from the code by ASP.NET Core. Swagger UI lets anyone try the API in a browser, which serves as the client stub. |
| **xUnit, Testcontainers and WebApplicationFactory** | Automated tests | Tests run against a real PostgreSQL in Docker. The double-booking protection depends on real database behaviour, so it cannot be tested with an in-memory fake. |
| **gitleaks, Trivy and OWASP ZAP** | Security testing | Free, widely used tools that each cover one layer: gitleaks finds secrets in the git history, Trivy finds known vulnerabilities and risky settings in the Docker image and configuration, and ZAP attacks the running API using its OpenAPI description. All three run in Docker, so nothing needs installing. |
| **SonarQube for IDE** | Static code analysis in the editor | Finds bugs, security vulnerabilities, security hotspots and code smells in the C# code while it is being written, with no server to run. |

## 5. Observability strategy

The goal is that any problem, such as a slow booking or an unexpected error, can be found and explained using one ID.

### 5.1 One trace ID for everything

Every request gets a **trace ID**. The same ID appears in:

- the `X-Trace-Id` response header, on every response, success or error (it is not repeated in the response body);
- every log line written while handling the request;
- the trace stored in Tempo.

If a customer reports a problem and quotes the trace ID, support can paste it into Grafana and see the logs and the full trace for that request.

If the caller already has a trace ID, the service continues it instead of starting a new one. It accepts the standard W3C `traceparent` header first, and the simpler `X-Trace-Id` header second.

### 5.2 Logging

- Logs are written as JSON to the console and sent to Loki.
- One summary line is written per request: method, route, status code and duration.
- Important booking events have their own log messages, for example `BookingConfirmed`, `BookingConflict` and `IdempotentReplay`, each with the IDs involved.
- No personal data is logged: no names, emails, phone numbers or vehicle VINs, and no request bodies.
- A client that cancels its own request is logged as information, not as an error.

### 5.3 Metrics

| Metric | What it shows |
|---|---|
| Bookings created | Booking volume, by dealership and service type |
| Booking conflicts | How often slots are already taken, by reason |
| Booking retries | How often a booking had to try again because of a clash |
| Idempotency outcomes | New, replayed, mismatched or still-running keys |
| Booking duration | How long bookings take |
| Availability duration | How long availability checks take |
| Built-in metrics | HTTP request times, .NET memory and threads, and database connection pool use |

Metric labels only use values with a small, fixed set of options, such as the conflict reason. IDs of appointments or customers are never used as labels.

### 5.4 Tracing

Each booking produces a trace that shows its steps: input check, each booking attempt, choosing the bay and technician, and saving. Database queries appear as their own steps automatically. A clash is recorded on the trace with its reason, so a slow or failed booking can be explained step by step.

In development every request is traced. In production, a sample of normal requests would be kept, plus all errors and all slow requests.

### 5.5 Dashboards, alerts and health

- **Dashboard:** booking response time, error rate, conflict rate by reason, replay rate and database connection use.
- **Alerts:** more than 1 % of requests failing with a server error over 5 minutes, booking response time (95th percentile) above 500 ms, or the readiness check failing.
- **Health checks:** `/health/live` shows the service is running; `/health/ready` shows it can reach the database.

---

## 6. How I used GenAI in the design phase

### 6.1 Tools and what each was used for

I used three AI tools, each for a different job. All decisions stayed with me.

| Step | Tool | What I used it for | What I did with the result |
|---|---|---|---|
| 1. Research | **Google Gemini** | A broad technical overview before touching the code: common design patterns and a draft architecture, a first list of edge cases, the trade-offs between options (for example ways to prevent double booking, and whether to use a cache), general system design, and a comparison of the four scenarios to decide which one to take. | I kept the ideas that fitted the challenge and dropped the rest. What remained became the list of decisions and constraints I gave to the next tool. |
| 2. Design in the repository | **Claude Code** | Read the challenge PDF and the existing project, then wrote this document, the diagrams, the database schema, the API contract and the Docker Compose setup. It also pointed out problems in the starting project, such as an empty `docker-compose.yml` and a mapping library that now needs a paid licence. | I reviewed every decision and section, asked for changes, and ran the setup to check that it works. |
| 3. Planning the implementation and version control | **Cursor** | Read the codebase and identified what had changed, then suggested how to organise the work in git: a branch for each piece of work and a commit for each logical change, with commit messages. From the design it also made an implementation plan and a checklist to follow step by step. | I chose the final branch names and commit messages, and used the plan and checklist to work through the implementation in order, ticking items off as each was finished and tested. |
| 4. Checking | Me | Testing the AI's claims against a real PostgreSQL database, running the monitoring stack, and validating the diagrams and API contract. | See 6.5. |

Gemini was faster for open questions that did not need the code. Claude Code worked inside the project, so its output matched the real setup (.NET 10, PostgreSQL, Serilog, OpenTelemetry) rather than a generic template. Cursor, working from the same codebase, turned the finished design into small, ordered steps with matching branches and commits, so the history shows one change at a time and each step can be reviewed on its own. When the tools disagreed, I treated that as a sign that the point needed checking.

### 6.2 How I prompted

- **Context first.** I asked Claude Code to read the challenge PDF and inspect the project before suggesting anything, so its design was based on what was actually there.
- **A clear role and a fixed list of questions.** I asked it to act as a principal backend architect and to give a decision, with trade-offs, on six specific topics: project structure and API, double booking, idempotency, whether to use Redis or WebSockets, parallel tasks, and cancellation. I stated the overlap rule and the use of UTC myself, so they could not drift.
- **Assumptions written down.** I told it to ask questions only if it was truly blocked, and otherwise to write each assumption down. These became the booking rules in 3.9.
- **Small, specific follow-ups.** I then changed the design one point at a time, for example removing the version number from the routes because the gateway handles it, adding the `Unknown` status, renaming the trace header to `X-Trace-Id`, redrawing the architecture diagram, and replacing the error format with my own Result pattern (`ServiceResponse` and `ApiResponse`) and PascalCase JSON. For the Result pattern I gave Claude Code the `ApiResponse` class I already use, and it adapted it to this project's PostgreSQL errors and booking codes.
- **A plan before code.** I asked Cursor to read the codebase and the changes, then suggest the branch and commits for each change and turn the design into a plan and checklist. I implement by following that checklist, so nothing in the design is forgotten and every change has its own commit.

### 6.3 Why I chose Scenario A

I used Gemini to compare the four scenarios by how much real backend engineering each one allows.

| Scenario | Main backend challenge |
|---|---|
| **A. Service Scheduler** (chosen) | Two resources, a bay and a qualified technician, must both be free for a whole time slot, and two requests at the same moment must never both win. |
| B. Inventory Dashboard | Filtering, an age calculation and saving a note. Mostly reading and writing records. |
| C. Sales Lead Tool | A list, a detail view and an activity log. Mostly reading and writing records. |
| D. Document Viewer | Calling two mocked services in parallel and combining the results. The difficult parts are simulated. |

Scenario A has a real rule to protect under load, which makes the design choices meaningful and testable. It is also close to Keyloop's own domain, since dealerships schedule workshop jobs every day. And it can be proven with a clear test: send 20 bookings at once to a dealership with 2 bays, and exactly 2 must succeed with no overlaps in the database.

### 6.4 Edge cases the AI helped me find

- Appointments that touch end-to-start must be allowed; a one-minute overlap must not.
- A start time without a time-zone offset, a time in the past, and a day when the clocks change.
- A dealership with no technician qualified for the service. This can never succeed, so it is a `422`, not a `409`.
- Cancelled appointments must not block a slot.
- The same vehicle booked twice at once, with or without an idempotency key.
- The same idempotency key sent twice at the same moment, or with a different body.
- The client disconnecting just before or just after the booking is saved.
- A bay from one dealership being used for a booking at another dealership.

### 6.5 How I checked the AI's output

I did not accept AI claims about database or library behaviour without evidence. So far I have checked:

- **The double-booking constraints, on a real PostgreSQL 17 database.** An overlapping booking for the same bay is rejected; back-to-back bookings are accepted; an overlapping cancelled booking is accepted; a status of `Unknown` is rejected.
- **The monitoring stack.** I started it with Docker Compose, sent test data, and confirmed that traces reach Tempo, metrics reach Prometheus, and Grafana can show both.
- **The database schema** compiles to valid PostgreSQL.
- **The API contract** passes an OpenAPI linter and loads in Swagger UI without errors.
- **All diagrams** render without errors.
- **The Docker images** used in Compose exist at the pinned versions.

The remaining claims, such as how PostgreSQL behaves when two transactions clash, how retries interact with transactions, and how the trace ID is picked up from request headers, will be proven by automated tests against a real database in Testcontainers. I will check that each test fails when the protection it covers is removed, so I know it really catches the problem.

AI-generated code is also checked with SonarQube for IDE, the same as code I write by hand. AI tools can produce code that compiles and passes its own tests but still has problems, such as a missing `await`, a `CancellationToken` that is not passed on, or an exception that is caught and ignored. SonarQube for IDE flags these in the editor as soon as the code is opened, so I fix them before committing.
