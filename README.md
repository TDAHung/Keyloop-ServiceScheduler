# Unified Service Scheduler

Backend for Scenario A of the Keyloop technical assessment: a REST API that books a service appointment only when a service bay and a qualified technician are both free for the whole service.

The design is described in [docs/SystemDesign.md](./docs/SystemDesign.md).

## Requirements

- **Docker** with Docker Compose v2, to run the API, the database and the monitoring tools.
- **.NET 10 SDK**, only needed to run the tests or to run the API outside Docker.
- These ports must be free: 8080, 5432, 3000, 3100, 3200, 4317, 4318 and 9090.

## Build and run

From the repository root:

```bash
docker compose up -d --build
```

This builds the API image and starts the API, PostgreSQL and the monitoring tools. When the API starts it creates the tables and adds the seed data, so there is no other step.

| What | Address |
|---|---|
| Swagger UI | http://localhost:8080/swagger |
| API document (OpenAPI) | http://localhost:8080/openapi/v1.json |
| Grafana (no login) | http://localhost:3000 |
| Business dashboard | http://localhost:3000/d/service-scheduler-business |
| Prometheus | http://localhost:9090 |

To stop everything:

```bash
docker compose down
```

Add `-v` to also delete the database, so the next start begins with fresh seed data.

## Try the API

The client side is mocked by Swagger UI, which can send every request from the browser, and by the cURL examples below.

The seed data has fixed IDs, so the examples work on every fresh database. All IDs start with `0193f2a4-0000-7000-8000-`; the table shows the last part.

| What | Name | Last part of the ID |
|---|---|---|
| Dealership | North London Service Centre, open 08:00 to 17:30 London time | `000000000001` |
| Service type | Oil change, 30 minutes | `0000000000a1` |
| Service type | Major service, 90 minutes | `0000000000a2` |
| Service type | MOT test, 45 minutes | `0000000000a3` |
| Customer | Sam Taylor | `0000000000c1` |
| Vehicle of Sam Taylor | Volkswagen Golf | `0000000000f1` |
| Vehicle of Sam Taylor | Ford Focus | `0000000000f2` |
| Customer | Jordan Lee | `0000000000c2` |
| Vehicle of Jordan Lee | Renault Clio | `0000000000f3` |

The dealership has two bays and two technicians. Two more dealerships, in Ho Chi Minh City and Hanoi, are seeded by [VietnamSeeder.cs](./Src/ServiceScheduler.Api/Data/Seeders/VietnamSeeder.cs).

A start time must be in the future, no more than 90 days ahead, on a 15-minute boundary, and the whole service must fit within opening hours. If the date in the examples has passed, use any date in the next 90 days.

**1. See which start times are free**

```bash
curl "http://localhost:8080/api/availability?DealershipId=0193f2a4-0000-7000-8000-000000000001&ServiceTypeId=0193f2a4-0000-7000-8000-0000000000a1&Date=2027-01-12"
```

Each start time is listed with the number of bays and technicians still free.

**2. Book an appointment**

```bash
curl -i -X POST "http://localhost:8080/api/appointments" \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: demo-001" \
  -d '{
    "DealershipId": "0193f2a4-0000-7000-8000-000000000001",
    "CustomerId": "0193f2a4-0000-7000-8000-0000000000c1",
    "VehicleId": "0193f2a4-0000-7000-8000-0000000000f1",
    "ServiceTypeId": "0193f2a4-0000-7000-8000-0000000000a1",
    "StartTime": "2027-01-12T09:00:00Z"
  }'
```

The answer is `201 Created`. The `Location` header holds the appointment's address, and the body shows the technician and bay that were given to it:

```json
{
  "Message": "Resource created successfully.",
  "DetailMessage": "",
  "Success": true,
  "Code": 2,
  "Data": {
    "Id": "01a28f85-a21f-7661-9821-d22b1894d36b",
    "Status": "Confirmed",
    "StartTime": "2027-01-12T09:00:00Z",
    "EndTime": "2027-01-12T09:30:00Z",
    "Technician": { "Id": "0193f2a4-0000-7000-8000-0000000000b7", "Name": "Alex Morgan" },
    "ServiceBay": { "Id": "0193f2a4-0000-7000-8000-0000000000d1", "Name": "Bay 1" }
  }
}
```

The real body also holds the dealership, customer, vehicle and service type.

**3. Send the same request again**

Run the command from step 2 again, with the same `Idempotency-Key`. The answer is `201 Created` with the same appointment and the header `Idempotent-Replayed: true`. No second appointment is created.

**4. Try to book the same vehicle again**

Run the command from step 2 without the `Idempotency-Key` line. The answer is `409 Conflict` with `Code` 1302, because the vehicle already has an appointment at that time.

**5. Read the appointment**

Use the `Id` from step 2:

```bash
curl "http://localhost:8080/api/appointments/01a28f85-a21f-7661-9821-d22b1894d36b"
```

Every response carries an `X-Trace-Id` header. In Grafana, that ID finds the request's trace and its log lines.

## Run the tests

Docker must be running. From the repository root:

```bash
dotnet test
```

The tests start their own PostgreSQL in a container, so they do not need the Compose stack and do not touch its database. There are 104 tests. They cover the scheduling rules, the booking and availability endpoints, the database constraints that prevent double booking, safe retries, and bookings made at the same moment.

## Run the API without Docker

This is optional. It is useful for debugging. Only the database runs in Docker:

```bash
docker compose up -d postgres
```

```bash
dotnet run --project Src/ServiceScheduler.Api --launch-profile http -- --ConnectionStrings:ServiceSchedulerConnectionString="Host=localhost;Port=5432;Database=scheduler;Username=scheduler;Password=scheduler" --Database:InitializeOnStartup=true
```

Swagger UI is then at http://localhost:5139/swagger. The user name and password are the defaults from [docker-compose.yml](./docker-compose.yml).

## AI Collaboration Narrative

### My strategy for guiding the AI

I used three AI tools and gave each one job. I made the design and the decisions; the AI reviewed them and did the work that follows from them.

| Tool | What I used it for |
|---|---|
| **Google Gemini** | Research before any code: design patterns, ways to prevent double booking, trade-offs, a first list of edge cases, and a comparison of the four scenarios. |
| **Claude Code** | Work inside the repository: reviewing the challenge and my design, redrawing my diagrams, generating the models, data configuration and seed data from my database diagram, writing code for the controllers to the design I gave it, the Swagger descriptions, the Grafana dashboard, and a review of the NuGet packages for known vulnerabilities. |
| **Cursor** | Reading the changes and suggesting a branch and commits for each piece of work, plus an implementation plan and checklist. |

The rules I followed when guiding them:

- **A short brief.** I rewrote the challenge PDF as a Markdown file with only what Scenario A needs. It is read at the start of every session, so a smaller brief saves tokens every time.
- **My design first.** I gave Claude Code my initial architecture, flow and database diagrams and asked for a review, not for a design from nothing. The models and data configuration were generated from my database diagram, so the tables and constraints in the code are the ones I designed.
- **My structure for the code.** I designed the controllers, the services, the dependency injection and the tests myself: the layers and what each one is responsible for, one `DependencyInjection` class per folder, the Result pattern the services return, and what each test has to prove. Claude Code wrote code to that design when I asked for it, and I reviewed it and reworked it by hand, for example removing helper methods and conversions I did not want and renaming the controllers and injected dependencies.
- **One layer at a time.** The work went in order: models and repositories first, then the services and controllers, then observability, each with its tests. Each step was small enough to read in full before the next one started.
- **My conventions, stated up front.** The AI had to follow the patterns I already use: my own Result pattern (`ServiceResponse` and `ApiResponse`), PascalCase JSON, full names with an underscore for injected dependencies, no one-line wrapper methods in services, and test names that read as sentences.
- **Assumptions written down.** When a requirement was unclear, the AI had to state its assumption instead of guessing silently. Those assumptions became the booking rules in the design document.

### How I verified and refined the output

I did not accept a claim about the database or a library without running it.

- **Against a real database.** The rule "no double booking" lives in PostgreSQL constraints, so the tests run on a real PostgreSQL started by Testcontainers, not on a fake. One test sends 8 bookings at the same moment for a slot with 2 bays and 2 technicians and checks that exactly 2 succeed, each with its own bay and technician.
- **By running the whole system.** I started the API and the monitoring stack with Docker Compose, sent requests, and checked that the logs, traces and metrics arrived in Grafana.
- **By comparing numbers.** For the Grafana dashboard I sent a known mix of requests and compared every number on the dashboard with what I had sent.
- **By reading the code.** I read each change before committing it and asked for changes one point at a time.

Things I found this way and had corrected:

| What was wrong | How it was found | What changed |
|---|---|---|
| Two bookings saved at the same moment could wait on each other until PostgreSQL broke the deadlock a second later. | Running the test that sends bookings at the same moment. | Bookings for one dealership are now saved one at a time, so the second one is refused at once. |
| The dashboard showed 13.46 bookings when 16 had been made. | Comparing the dashboard with the requests I had sent. | The queries now count exactly. |
| Response times all fell into one bucket, so the 95th percentile was meaningless. | Looking at the raw metric in Prometheus. | The duration metrics got bucket limits in seconds. |
| The trace list was full of the API's own log uploads. | A trace table in Grafana did not show my latest request. | Those uploads are no longer traced. |
| A service type was shared by all dealerships. | My review of the data model. | Each service type now belongs to one dealership, enforced by the database. The migration was tried forwards and backwards on a copy of my database before I kept it. |
| The design document described features that were not built. | Reading the document next to the code. | The document now describes only what exists, plus a list of edge cases that are not handled. |

### How I ensured the final quality

- **Tests.** 104 automated tests pass. They cover the scheduling rules, the booking and availability endpoints, the database constraints, safe retries with an `Idempotency-Key`, bookings made at the same moment, the seed data, the business metrics and the generated API document.
- **Static analysis.** AI-written code is checked with SonarQube for IDE in the editor, the same as code I write by hand. It catches what compiles and passes tests but is still wrong, such as a missing `await` or an exception that is caught and ignored.
- **Dependencies.** `dotnet list package --vulnerable --include-transitive` reports no known vulnerability in any project.
- **Small commits.** Every logical change has its own commit with a message that says what it does, so each step can be reviewed and undone on its own. I made every commit myself.
- **Documentation that matches the code.** The API document is generated from the code, and a test checks its endpoints and field names. The diagrams and the design document were compared with the code after the implementation was finished.

More detail on the design phase, including the prompts and the edge cases the AI helped me find, is in section 6, "How I used GenAI in the design phase", of [the design document](./docs/SystemDesign.md).
