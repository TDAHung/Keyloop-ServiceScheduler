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
    Client["Client stub<br/>Swagger UI · cURL"]
    GW["API Gateway (external)<br/>auth · versioning /v1.0.1/api/… → /api/…"]

    subgraph Host["ServiceScheduler.Api (stateless, scales out)"]
        direction TB
        MW["Middleware<br/>X-Trace-Id header · request log"]
        CTRL["Controllers<br/>Appointments · Availability"]
        subgraph Svc["Services"]
            direction TB
            BOOK["Appointment service<br/>booking · safe retries"]
            AVQ["Availability<br/>service"]
            VAL["Validators"]
            MET["Business<br/>metrics"]
        end
        subgraph Rules["Business rules · no database code"]
            direction TB
            SR["Scheduling rules<br/>overlap · free slots · choice of bay and technician"]
        end
        subgraph Data["Data access"]
            direction TB
            REPO["Repositories"]
            DB["DbContext<br/>EF Core 10"]
            SEED["Migrations + seed data<br/>applied at startup"]
        end
        MW --> CTRL --> Svc
        Svc --> Rules
        Svc --> Data
    end

    PG[("PostgreSQL 17<br/>exclusion constraints<br/>no overlapping bookings")]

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

    Client -->|"HTTPS JSON · Idempotency-Key"| GW
    GW -->|"/api/…"| MW
    Data -->|"Npgsql pool"| PG
    Host -. "traces + metrics (OTLP) · logs (Serilog)" .-> Obs

    classDef api fill:#dae8fc,stroke:#6c8ebf,color:#1a1a1a
    classDef domain fill:#d5e8d4,stroke:#82b366,color:#1a1a1a
    classDef data fill:#fff2cc,stroke:#d6b656,color:#1a1a1a
    classDef obs fill:#f5f5f5,stroke:#999999,color:#1a1a1a
    classDef client fill:#e1d5e7,stroke:#9673a6,color:#1a1a1a
    class MW,CTRL,BOOK,AVQ,VAL,MET,REPO,DB,SEED api
    class SR domain
    class PG data
    class COL,TEMPO,PROM,LOKI,GRAF obs
    class Client,GW client
```

**Colour key:** purple is outside the service, blue is the API service, green is the business rules, yellow is the database, and grey is observability.

The editable sources for the diagrams are in [`docs/diagrams`](diagrams):

| Diagram | File | How to open it |
|---|---|---|
| Architecture (above) | [diagrams/architecture.mmd](diagrams/architecture.mmd) | GitHub, VS Code, or mermaid.live |
| Database schema | [diagrams/database.dbml](diagrams/database.dbml) | dbdiagram.io → Import → DBML |
| Booking flow | [diagrams/booking-flow.drawio](diagrams/booking-flow.drawio) | app.diagrams.net → Open from → Device |
| API contract | Generated from the code | Swagger UI at `/swagger` on the running service |
| Business dashboard | [service-scheduler-business.json](../observability/grafana/provisioning/dashboards/service-scheduler-business.json) | Grafana → Dashboards → Service Scheduler (loaded automatically) |

---

## 2. Components and their roles

### Outside the service

| Component | Role |
|---|---|
| **Client stub** | Stands in for the customer-facing app. Testers call the API through Swagger UI or cURL. |
| **API Gateway** | Handles authentication and API versioning. It publishes the public versioned path (for example `/v1.0.1/api/appointments`) and forwards the request to the service's unversioned route (`/api/appointments`). The service itself contains no version numbers. The gateway is outside this repository. |

### Inside the API service

The service is one ASP.NET Core application. It keeps no state in memory between requests, so more copies can be started behind the gateway when load grows.

| Component | Role |
|---|---|
| **Middleware** | Runs on every request. It adds the `X-Trace-Id` header to the response and writes one log line per request. |
| **Controllers** | Receive the HTTP requests for appointments and availability, pass them to a service, and send back the service's result as an HTTP status and the standard response body (see 3.8). |
| **Appointment service** | Runs a booking: checks the booking rules, finds a free bay and a free qualified technician, and saves the appointment. If another booking takes the slot first, it looks again at what is still free. It also makes retried requests safe: the same `Idempotency-Key` sent twice returns the first result and does not book twice. |
| **Availability service** | Works out which start times are free for a dealership, service type and day. The answer is a guide only; it does not hold the slot. |
| **Validators** | Check the shape of the input: required fields and correct formats. |
| **Scheduling rules** | The business rules as plain code with no database access: when two time slots overlap, which start times are free, which bay and technician to pick, and the dealership's opening hours. |
| **Repositories** | Everything that talks to PostgreSQL: reading the data, saving a booking in one transaction, and turning a database rejection into a clear booking result. |
| **Migrations and seed data** | Create the database schema and add demo data when the service starts: one dealership in the UK and two in Vietnam, each with its own bays, technicians, customers and vehicles. This is controlled by a setting and is switched on for local runs and Docker Compose. |
| **Standard response** | Every response, success or error, has the same body. Services return a result (success with data, or failure with a code) and never throw exceptions for expected outcomes such as "no bay free". |
| **Business metrics** | Count bookings, conflicts, retries and idempotency outcomes, and time booking and availability requests (see 5.3). |

The code has two projects and one test project:

| Project | Contents |
|---|---|
| `Src/ModelContracts` | The types shared across the solution: the standard response, the result codes, the request and response DTOs, and the database entities. |
| `Src/ServiceScheduler.Api` | The application: controllers, services, validators, scheduling rules, repositories, migrations, and the logging and telemetry setup. |
| `Tests/ServiceScheduler.Api.Tests` | Fast tests of the rules with no database, and full API tests against a real PostgreSQL in Docker. |

### Database

| Component | Role |
|---|---|
| **PostgreSQL 17** | Stores dealerships with their service bays, technicians and service types, plus technician skills, customers, vehicles, appointments and idempotency keys. It is also the final guard against double booking (see below). |

The rule "no two confirmed appointments may overlap for the same bay, technician or vehicle" is written into the database as three **exclusion constraints**. If two requests try to save overlapping appointments, PostgreSQL accepts the first and rejects the second, no matter how many API servers are running. Appointments that touch end-to-start (09:00–10:00 then 10:00–11:00) are allowed.

Each appointment has a **status**, stored as an enum:

| Status | Meaning |
|---|---|
| `Unknown` | The status was never set. It exists only because C# enums default to `0`. The database refuses to store it, so a coding mistake cannot create an appointment that looks booked but does not hold its slot. |
| `Confirmed` | A booked appointment. It holds its bay, technician and vehicle for its time slot. |
| `Cancelled` | Kept for history. It no longer holds the slot. Nothing sets this status yet (see 3.11). |

The full schema, with every column and key, is in [database.dbml](diagrams/database.dbml).

### Observability

| Component | Role |
|---|---|
| **OpenTelemetry Collector** | Receives traces and metrics from the API and passes them on: traces to Tempo, metrics to Prometheus. |
| **Tempo** | Stores traces, so a single request can be followed step by step. |
| **Prometheus** | Stores metrics such as booking counts, conflicts and response times. |
| **Loki** | Stores the structured application logs, which the API sends to it directly. |
| **Grafana** | One screen over all three. From a log line you can jump to its trace, and from a trace back to its logs. It also shows the business dashboard (see 5.5). |

---

## 3. Data flow

### 3.1 The API

| Request | What it does | Success response |
|---|---|---|
| `POST /api/appointments` | Books an appointment. The system picks the bay and technician. | `201 Created`, with the new appointment and its address in the `Location` header |
| `GET /api/appointments/{Id}` | Returns one appointment. | `200 OK` |
| `GET /api/availability?DealershipId=…&ServiceTypeId=…&Date=YYYY-MM-DD` | Lists free start times for one day of the dealership's local calendar. | `200 OK` |

All JSON property names and query parameters use **PascalCase**, the .NET naming style (`DealershipId`, `StartTime`). Enum values are sent as their names (`"Confirmed"`).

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
            "ServiceBay": { "Id": "…", "Name": "Bay 1" }, … } }
```

The client sends only the start time. The server works out the end time from the service type's duration, so a client cannot shorten a job to fit it into a gap.

The full contract, with every field, response code and description, is generated from the code and shown in Swagger UI at `/swagger` when the service runs locally.

### 3.2 Booking an appointment: the normal path

[booking-flow.drawio](diagrams/booking-flow.drawio) shows every branch of the booking flow on one page. The steps are:

1. The client sends `POST /api/appointments` through the gateway.
2. The service checks the input format. A bad format returns `400 Bad Request`.
3. If the request has an `Idempotency-Key` that was used before, the earlier result is returned (see 3.4).
4. The service loads the dealership, service type, customer and vehicle, and checks the booking rules (listed in 3.9). A broken rule returns `422 Unprocessable Entity`.
5. The service finds the bays and qualified technicians that are free for the whole time slot, and picks one of each. If none is free, it returns `409 Conflict`.
6. The appointment is saved with status `Confirmed` in one database transaction, together with the `Idempotency-Key` if one was sent.
7. The client receives `201 Created` with the appointment in `Data` and its address in the `Location` header.

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant API as Controller
    participant S as Appointment service
    participant DB as PostgreSQL

    C->>API: POST /api/appointments
    API->>S: Book appointment
    S->>S: Check input format
    S->>DB: Was this Idempotency-Key used before?
    S->>DB: Load dealership, service type, customer, vehicle
    S->>S: Check booking rules
    S->>DB: Find free bays and free qualified technicians
    S->>S: Pick one bay and one technician
    S->>DB: Save key and appointment (Confirmed) in one transaction
    API-->>C: 201 Created + Location + X-Trace-Id
```

### 3.3 Two people booking the same slot at the same time

Both requests may see the same bay as free, because neither has saved yet. Both then try to save. Bookings for the same dealership are saved one at a time, so the second request waits for the first to finish. PostgreSQL then rejects the second one because it would overlap.

The service does not give up straight away. It waits a few milliseconds, looks again at what is still free, and tries another bay or technician. It tries up to three times. If nothing is free, the client gets `409 Conflict` with a `Code` it can act on, such as `1300` NoBayAvailable. If the slot is still being fought over after three tries, the client gets `409` with `Code` `1303` SlotContended and can try again.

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
    else No bay or technician is left
        B-->>B: 409 Conflict, Code 1300 or 1301
    end
```

A request never waits longer than 3 seconds for another booking to finish. If the database cannot be reached at all, the client gets `503 Service Unavailable` and can send the request again.

### 3.4 Retrying a request safely

A client may send the same booking twice, for example because the network dropped the first response. To make this safe, the client can send an `Idempotency-Key` header with a unique value.

- **First call:** the key is saved in the same transaction as the appointment, together with a fingerprint of the request body. Either both are saved or neither is.
- **Same key, same body:** the client gets the original appointment again with `201`, `Code` `5` (Replayed) and the header `Idempotent-Replayed: true`. No second appointment is created.
- **Same key, different body:** the client gets `422` with `Code` `1408` (IdempotencyKeyReused), because the key has been reused for a different request.
- **Same key while the first call is still running:** the second call waits up to 3 seconds for the first to finish, then returns its result. If the first is still running, it returns `409` with `Code` `1304` (IdempotencyKeyInProgress).

Keys are kept for 24 hours; an expired key is removed the next time it is used. Only successful bookings are stored, so a request that failed can simply be sent again.

Even without a key, the same vehicle cannot be booked twice for overlapping times: the client gets `409` with `Code` `1302` (VehicleAlreadyBooked).

### 3.5 When the client gives up

Every database call receives the request's cancellation signal, so work stops as soon as the client disconnects.

A booking is saved in a single transaction, so it is either fully saved or not saved at all; it is never left half-saved. A client that did not receive an answer can send the request again with the same `Idempotency-Key`: if the booking was saved, it gets that booking back, and if not, a new one is made.

### 3.6 Checking availability

`GET /api/availability` loads the dealership's bays, its technicians who are qualified for the service type, and the confirmed appointments for that day. The scheduling rules then work out every 15-minute start time where at least one bay and one qualified technician are free for the full duration. Start times that have already passed are left out. Nothing is written to the database, and nothing is held: another customer may still book the time before this one does.

### 3.7 Responses the client can receive

Every response body, success or error, has the same five fields: `Success`, `Code`, `Message`, `DetailMessage` and `Data`. The HTTP status is decided by the `Code`:

| HTTP status | `Code` | When |
|---|---|---|
| `201 Created` | `2` Created, `5` Replayed | The appointment was booked, or replayed from an earlier identical request. |
| `200 OK` | `0` Success, `1` SuccessNoRecords | An appointment or availability was returned. `1` means the list is empty, for example no free slots that day. |
| `400 Bad Request` | `1002` ValidationFailed | The input is badly formed, for example a missing field or a start time without a time-zone offset. `DetailMessage` names the field. |
| `404 Not Found` | `1003` NotFound | No appointment has that ID. |
| `409 Conflict` | `1300`–`1304` | The slot is taken right now: `1300` NoBayAvailable, `1301` NoQualifiedTechnicianAvailable, `1302` VehicleAlreadyBooked, `1303` SlotContended, `1304` IdempotencyKeyInProgress. Another time, or a later retry, may work. |
| `422 Unprocessable Entity` | `1400`–`1408` | The request breaks a booking rule and can never succeed as sent, for example `1404` StartTimeInPast, `1407` OutsideOpeningHours, `1403` NoQualifiedTechnician, `1408` IdempotencyKeyReused. |
| `503 Service Unavailable` | `1101` DatabaseUnavailable | The database is not reachable. Safe to retry. |
| `500 Internal Server Error` | `1001` and other general codes | An unexpected error. `DetailMessage` is empty, so no internal details are exposed. |

The trace ID is not part of the body; it is always in the `X-Trace-Id` response header. Swagger UI lists the codes each endpoint can return.

### 3.8 From service result to HTTP response (Result pattern)

Expected outcomes, such as "no bay is free" or "the start time is in the past", are normal results, not errors in the code. So the services do not throw exceptions for them. Each service returns a result that is either a success with data or a failure with a code. The result also knows which HTTP status belongs to its code, so every endpoint answers in the same way.

```mermaid
flowchart LR
    S["Service<br/>returns a result:<br/>success + data, or failure + code"]
    C["Controller"]
    R["HTTP response<br/>status from the code<br/>+ standard body + X-Trace-Id header"]
    E["Unexpected exception"]
    X["Turned into an error code<br/>and written to the log"]
    S --> C --> R
    E --> X --> S
```

| Part | Role |
|---|---|
| `ServiceResponse` | The result a service returns. It decides the code, the message and the HTTP status. |
| `ApiResponse` | The JSON body the client receives. It only carries the result and has no logic of its own. |
| Result codes | One list of numbered codes. Each range of codes maps to one HTTP status (see 3.7). |

For a booking:

1. If a booking rule is broken, the service returns a failure with that rule's code, for example `1404` StartTimeInPast. Nothing is thrown.
2. If no bay or qualified technician is free, it returns a failure with code `1300` or `1301`.
3. If the appointment is saved, it returns a success with the appointment and code `2` Created.

The controller sends the result's HTTP status and body, and adds the `Location` header for a `201`. It has no logic of its own for the different outcomes.

An unexpected exception, such as a lost database connection, is caught by the service, written to the log and turned into a failure code. The exception text is never sent to the client. Input that cannot be read at all, for example malformed JSON, is answered with the same body and code `1002`. So the client only ever has to handle one body shape.

### 3.9 Booking rules

| Topic | Rule |
|---|---|
| Time | Times must include a time-zone offset. They are stored in UTC. Opening hours are checked in the dealership's own time zone, so daylight-saving changes are handled. |
| Overlap | Two appointments overlap if one starts before the other ends. Back-to-back appointments do not overlap. |
| Service types | Each dealership has its own list of service types. A service type can only be booked at the dealership it belongs to, and its code is unique within that dealership. |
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
| **API1** Broken object level authorization | `GET /api/appointments/{Id}` returns customer and vehicle details to anyone who knows the ID. | The gateway authenticates every caller, and the service is meant to be reachable only through it. The service itself does not check which caller may read which appointment. Appointment IDs are UUIDv7, which are hard to guess but reveal when the appointment was created, so they are not treated as a secret. |
| **API3** Broken object property level authorization | Responses could include more data than the client needs. | Responses are built from DTOs, never from database entities. Only the fields in the API contract are returned. Clients cannot set server-owned fields such as `EndTime`, `Status`, the bay or the technician. |
| **API4** Unrestricted resource consumption | A flood of booking requests could overload the database. | Waiting for another booking is capped at 3 seconds, a booking is tried at most three times, and start times are limited to the next 90 days. |
| **API8** Security misconfiguration | Development settings could reach a real environment, or errors could expose internals. | Swagger UI and the OpenAPI document are only served in the Development and Local environments. Unexpected errors always return an empty `DetailMessage`. The settings in Docker Compose (Grafana anonymous admin, PostgreSQL published on port 5432, default passwords) are for local use only. |
| **API9** Improper inventory management | Old or undocumented endpoints stay exposed. | The API document is generated from the code, so every endpoint is listed, and the gateway only routes the versions it publishes. |
| **Injection** | Text and IDs from the request reach SQL queries. | All database access goes through EF Core, which sends values as parameters. IDs are bound as GUIDs, so any other text is rejected before it reaches the database. |
| **Data exposure in logs** | Personal data could end up in log files. | Log messages contain IDs only, never names, emails, phone numbers, VINs or request bodies. |

### 3.11 Edge cases not handled in this version

Scenario A asks for three things: a booking for a vehicle, service type and dealership at a desired time; a check that a service bay and a qualified technician are both free for the whole service; and a saved appointment that links the customer, vehicle, technician and bay. The edge cases below belong to those three requirements and are not handled yet.

| Requirement | Edge case | What happens today |
|---|---|---|
| Booking | The customer wants to cancel or move an appointment. | There is no request for it. The appointment keeps its bay, technician and time. The `Cancelled` status exists and frees the slot in the database, but nothing sets it. |
| Booking | The customer or the vehicle is new. | Customers and vehicles come from seed data only. A booking for an unknown customer or vehicle is refused with `422`. |
| Booking | The job takes longer than one working day. | It is refused, because the whole appointment must fit within the opening hours of one day. |
| Availability | The dealership is closed on some days, such as Sundays or public holidays. | Opening hours are the same every day, so those days can be booked. |
| Availability | A technician is on leave, on another shift, or on a break. | Every active technician counts as free for the whole of the opening hours. |
| Availability | A service needs a particular kind of bay, for example one with a lift. | Any active bay can be given to any service. |
| Availability | Time is needed between two jobs to move the car or clean the bay. | There is no gap: the next appointment can start the minute the previous one ends. |
| Appointment record | A bay or technician is switched to inactive while it still has future appointments. | It gets no new bookings, but its existing appointments stay as they are and are not moved to another bay or technician. |

---

## 4. Technologies and why I chose them

| Technology | Used for | Why |
|---|---|---|
| **.NET 10 and ASP.NET Core** (controllers) | The API service | Already set up in the project. Long-term support release. Has built-in OpenAPI support and a testable clock. |
| **PostgreSQL 17** | The database | Its exclusion constraints can enforce "no overlapping bookings" directly in the database. This gives a strong guarantee with very little application code, and it keeps working when the API runs on several servers. |
| **Entity Framework Core 10 with Npgsql** | Database access and migrations | Quick to write and maintain for this kind of data, and the schema is kept in code as migrations. Raw SQL is used only where EF Core has no equivalent: the exclusion constraints and the short lock taken while a booking is saved. |
| **UUIDv7** | Appointment IDs | Unique without asking the database, safe to show to clients, and time-ordered so the database index stays efficient. |
| **FluentValidation** | Checking input format | Keeps input checks in small, readable classes, separate from the business rules. |
| **Hand-written mapping** | Turning database objects into API responses | There are only a few response types, so simple mapping methods are clearer than a mapping library and are checked by the compiler. |
| **Result pattern** (`ServiceResponse` and `ApiResponse`) | Returning outcomes from services and building every response body | Expected outcomes such as "slot taken" are returned as values, not thrown, which is cheaper and easier to follow. One body shape and one list of numeric codes means a client can branch on `Code`. |
| **System.Text.Json with PascalCase** | JSON in and out | Built into .NET. Property names are kept exactly as declared in C# (PascalCase), and enums are sent as their names. |
| **Serilog** | Structured logging | Writes logs as JSON with named fields, which makes them easy to search. It adds the trace ID to every log line automatically. |
| **OpenTelemetry** | Traces and metrics | A vendor-neutral standard, so the monitoring tools can be changed without changing the code. |
| **OpenTelemetry Collector, Tempo, Prometheus, Loki, Grafana** | Storing and viewing telemetry | Free, open-source tools that run locally in Docker. Grafana links logs, metrics and traces together. |
| **Docker Compose** | Running everything locally | One command starts the API, the database and the full monitoring stack. |
| **OpenAPI and Swagger UI** | API documentation and a simple client | The API document is generated from the code, and its descriptions come from the comments on the controllers and DTOs, so the documentation is written once, next to the code. Swagger UI lets anyone try the API in a browser, which serves as the client stub. |
| **xUnit, Testcontainers and WebApplicationFactory** | Automated tests | Tests run against a real PostgreSQL in Docker. The double-booking protection depends on real database behaviour, so it cannot be tested with an in-memory fake. |
| **SonarQube for IDE** | Static code analysis in the editor | Finds bugs, security vulnerabilities, security hotspots and code smells in the C# code while it is being written, with no server to run. |

## 5. Observability strategy

The goal is that any problem, such as a slow booking or an unexpected error, can be found and explained using one ID.

### 5.1 One trace ID for everything

Every request gets a **trace ID**. The same ID appears in:

- the `X-Trace-Id` response header, on every response, success or error (it is not repeated in the response body);
- every log line written while handling the request;
- the trace stored in Tempo.

If a customer reports a problem and quotes the trace ID, support can paste it into Grafana and see the logs and the full trace for that request.

If the caller already has a trace and sends the standard W3C `traceparent` header, the service continues that trace and does not start a new one.

### 5.2 Logging

- Logs are written as JSON to the console and to a daily file, and are sent to Loki.
- One summary line is written per request: method, path, status code and duration.
- A confirmed booking and a booking that lost a race to another one each have their own log message, with the IDs involved. Unexpected errors are logged with their error code.
- No personal data is logged: no names, emails, phone numbers or vehicle VINs, and no request bodies.
- A client that cancels its own request is logged as information, not as an error.

### 5.3 Metrics

The service records six business metrics of its own, next to the built-in ones.

| Metric | Name in Prometheus | What it shows |
|---|---|---|
| Bookings created | `scheduler_bookings_created_total` | Booking volume, by dealership and service type |
| Booking conflicts | `scheduler_bookings_conflicts_total` | How often the requested time was not available, by reason: no bay, no technician, vehicle already booked, or slot contended |
| Booking retries | `scheduler_bookings_retries_total` | How often a booking had to look again because another booking took its bay, technician or vehicle first |
| Idempotency outcomes | `scheduler_idempotency_outcomes_total` | What happened to requests that sent an `Idempotency-Key`: new, replayed, mismatched or still in progress |
| Booking duration | `scheduler_booking_duration_seconds` | How long booking requests take, by outcome |
| Availability duration | `scheduler_availability_duration_seconds` | How long availability checks take, by outcome |
| Built-in metrics | `http_server_*`, `dotnet_*`, `db_client_*` | HTTP request times, .NET memory and threads, and database connection use |

A replayed request is not counted as a new booking, because its appointment was counted when it was first made.

Metric labels only use values with a small, fixed set of options, such as the conflict reason, plus the dealership and the service type code. IDs of appointments, customers or vehicles are never used as labels.

### 5.4 Tracing

Each request produces a trace: one step for the HTTP request and one step for every database query it runs. So a slow booking shows which query took the time, and a booking that had to retry shows its repeated queries.

Every request is traced. Requests for the API documentation pages are left out, and so are the service's own log uploads to Loki, so the list of traces only shows real API requests.

### 5.5 Business dashboard

Grafana loads one dashboard automatically when the stack starts: **Service Scheduler - Business metrics**, in the folder *Service Scheduler*. It is built only on the six business metrics from 5.3, and every number follows the time range selected at the top of the dashboard.

| Section | Question it answers | What it shows |
|---|---|---|
| **Overview** | How is booking doing? | Six headline numbers: bookings created, booking requests, conflict rate, lost races retried, and the 95th-percentile time of booking and availability requests |
| **Bookings** | What is being booked, and where? | Bookings over time by service type, totals by service type, and totals by dealership |
| **Conflicts and outcomes** | How often is a requested time not available, and why? | Conflicts over time by reason, totals by reason, and all booking requests by outcome |
| **Safe retries** | How often do clients retry, and how often do bookings race each other? | Outcomes of requests that sent an `Idempotency-Key`, and lost races retried over time |
| **Response time** | How long does a customer wait? | Median and 95th-percentile time of booking and availability requests |

The counts on the dashboard are exact whole numbers: a booking made straight after the service starts is counted too. Each reason and outcome keeps the same colour on every chart, and the colours were checked to stay distinguishable for colour-blind readers in both the dark and the light Grafana theme.

### 5.6 Finding the data in Grafana

Grafana runs at `http://localhost:3000` when the stack is started with Docker Compose, and its three data sources are set up automatically. For anything the dashboard does not show, open **Explore**, pick a data source, and query by the service name `ServiceSchedulerApi`.

| To see | Data source | Example query |
|---|---|---|
| The trace of one request | Tempo | Paste the value of the `X-Trace-Id` response header |
| All recent traces | Tempo | `{ resource.service.name = "ServiceSchedulerApi" }` |
| Bookings created, by service type | Prometheus | `sum by (service_type) (scheduler_bookings_created_total)` |
| Conflicts, by reason | Prometheus | `sum by (reason) (scheduler_bookings_conflicts_total)` |
| Logs of the service | Loki | `{service_name="ServiceSchedulerApi"}` |

The three are linked: a log line in Loki has a link to its trace in Tempo, and a trace in Tempo has a link back to its logs.

The addresses the API sends its telemetry to are settings. An empty address switches that destination off, so the API also runs with no monitoring stack beside it.

---

## 6. How I used GenAI in the design phase

### 6.1 Tools and what each was used for

I used three AI tools, each for a different job. The initial design and every decision are mine. The AI tools reviewed the design, redrew it and produced the repetitive parts.

| Step | Tool | What I used it for | What I did with the result |
|---|---|---|---|
| 1. Research | **Google Gemini** | A broad technical overview before touching the code: common design patterns and a draft architecture, a first list of edge cases, the trade-offs between options (for example ways to prevent double booking, and whether to use a cache), general system design, and a comparison of the four scenarios to decide which one to take. | I kept the ideas that fitted the challenge and dropped the rest. What remained went into my initial design. |
| 2. Initial design | Me | The first architecture, booking flow and database diagrams, and the list of decisions and constraints. | This is what I gave to Claude Code. |
| 3. Review and generation in the repository | **Claude Code** | Reviewing the challenge and my design, redrawing the diagrams, and generating code and configuration from my database diagram. The table below lists each job. | I reviewed each result, asked for changes, and ran it to check that it works (see 6.5). |
| 4. Planning the implementation and version control | **Cursor** | Read the codebase and identified what had changed, then suggested how to organise the work in git: a branch for each piece of work and a commit for each logical change, with commit messages. From the design it also made an implementation plan and a checklist to follow step by step. | I chose the final branch names and commit messages, and used the plan and checklist to work through the implementation in order, ticking items off as each was finished and tested. |
| 5. Checking | Me | Testing the AI's claims against a real PostgreSQL database, running the monitoring stack, and validating the diagrams and API contract. | See 6.5. |

What I used Claude Code for:

| Job | What I gave it | What it produced |
|---|---|---|
| **Review of the challenge** | My own Markdown rewrite of the challenge, not the PDF. The rewrite holds only what Scenario A needs, as plain text, so each session spends fewer tokens on the brief and has more room for the code. | A check of my design against the three requirements of Scenario A, with the gaps and edge cases it found (see 6.4). It also pointed out problems in the starting project, such as an empty `docker-compose.yml` and a mapping library that now needs a paid licence. |
| **Diagrams** | My initial diagrams. | The same designs redrawn so they are cleaner and easier to read: the architecture and sequence diagrams in this document, the booking flow ([booking-flow.drawio](diagrams/booking-flow.drawio)) and the database diagram ([database.dbml](diagrams/database.dbml)). |
| **Models and data configuration** | My database diagram. | The model classes and the EF Core configuration for every table: columns, keys, relationships and the constraints that prevent double booking. |
| **Seed data** | The models and the places I wanted to demonstrate. | Seeders with fixed IDs: one dealership in the UK and two in Vietnam, with their bays, technicians, skills, service types, customers and vehicles. |
| **Swagger** | The controllers and request and response types. | The description of each endpoint, field and response code that Swagger UI shows. |
| **Grafana dashboard** | The business metrics from 5.3. | The business dashboard described in 5.5. |
| **NuGet package review** | The package list of the solution. | A check of every package, including the ones pulled in indirectly, against the published list of known vulnerabilities (result in 6.5). |

Gemini was faster for open questions that did not need the code. Claude Code worked inside the project, so its output matched the real setup (.NET 10, PostgreSQL, Serilog, OpenTelemetry) rather than a generic template. Cursor, working from the same codebase, turned the finished design into small, ordered steps with matching branches and commits, so the history shows one change at a time and each step can be reviewed on its own. When the tools disagreed, I treated that as a sign that the point needed checking.

### 6.2 How I prompted

- **A short brief instead of the PDF.** I rewrote the challenge as a Markdown file and gave Claude Code that file. It is read at the start of every session, so a smaller brief saves tokens every time.
- **My design first, then a review.** I gave Claude Code my initial design and asked it to act as a principal backend architect and review it, with trade-offs, on six specific topics: project structure and API, double booking, idempotency, whether to use Redis or WebSockets, parallel tasks, and cancellation. I stated the overlap rule and the use of UTC myself, so they could not drift.
- **Assumptions written down.** I told it to ask questions only if it was truly blocked, and otherwise to write each assumption down. These became the booking rules in 3.9.
- **Generate from the diagram, not from a description.** For the models, the data configuration and the seed data I pointed Claude Code at my database diagram, so the tables, columns and constraints in the code are the ones I designed. For the diagrams I asked it to keep my structure and only improve the layout and wording.
- **Small, specific follow-ups.** I then changed the result one point at a time, for example removing the version number from the routes because the gateway handles it, adding the `Unknown` status, renaming the trace header to `X-Trace-Id`, redrawing the architecture diagram, and replacing the error format with my own Result pattern (`ServiceResponse` and `ApiResponse`) and PascalCase JSON. For the Result pattern I gave Claude Code the `ApiResponse` class I already use, and it adapted it to this project's PostgreSQL errors and booking codes.
- **A plan before code.** I asked Cursor to read the codebase and the changes, then suggest the branch and commits for each change and turn the design into a plan and checklist. I implement by following that checklist, so nothing in the design is forgotten and every change has its own commit.

### 6.3 Why I chose Scenario A

I used Gemini to compare the four scenarios by how much real backend engineering each one allows.

| Scenario | Main backend challenge |
|---|---|
| **A. Service Scheduler** (chosen) | Two resources, a bay and a qualified technician, must both be free for a whole time slot, and two requests at the same moment must never both win. |
| B. Inventory Dashboard | Filtering, an age calculation and saving a note. Mostly reading and writing records. |
| C. Sales Lead Tool | A list, a detail view and an activity log. Mostly reading and writing records. |
| D. Document Viewer | Calling two mocked services in parallel and combining the results. The difficult parts are simulated. |

Scenario A has a real rule to protect under load, which makes the design choices meaningful and testable. It is also close to Keyloop's own domain, since dealerships schedule workshop jobs every day. And it can be proven with a clear test: send 8 bookings at once for one slot at a dealership with 2 bays and 2 qualified technicians, and exactly 2 must succeed, each with its own bay and technician.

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
- **The monitoring stack.** I started it with Docker Compose, sent test data, and confirmed that traces reach Tempo, metrics reach Prometheus, logs reach Loki, and Grafana can show all three.
- **The database schema** compiles to valid PostgreSQL.
- **The API document** generated from the code loads in Swagger UI without errors, and a test checks that it lists the three endpoints with the agreed field names.
- **All diagrams** render without errors, and I compared each redrawn diagram with my original and with the code.
- **The generated models and data configuration.** The migration built from them is applied to a real PostgreSQL in the tests, and the tests check the constraints one by one.
- **The seed data.** Tests check that it is added only once and that a booking can be made with it.
- **The Grafana dashboard.** I sent a known mix of requests and compared every number on the dashboard with Prometheus. They matched exactly.
- **The NuGet packages.** `dotnet list package --vulnerable --include-transitive` reports no known vulnerability in any of the three projects (checked on 20 December 2026). The only remark is that `xunit` 2.9.3 is marked as legacy in favour of `xunit.v3`, which is not a security problem.
- **The Docker images** used in Compose exist at the pinned versions.

The claims about behaviour under load are covered by automated tests against a real PostgreSQL started by Testcontainers: simultaneous bookings of one slot never double-book a bay or technician, simultaneous retries with one idempotency key create one appointment, and the database rejects overlapping bookings, an `Unknown` status, and a technician from another dealership.

AI-generated code is also checked with SonarQube for IDE, the same as code I write by hand. AI tools can produce code that compiles and passes its own tests but still has problems, such as a missing `await`, a `CancellationToken` that is not passed on, or an exception that is caught and ignored. SonarQube for IDE flags these in the editor as soon as the code is opened, so I fix them before committing.
