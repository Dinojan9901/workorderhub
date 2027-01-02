# WorkOrderHub

[![CI](https://github.com/Dinojan9901/workorderhub/actions/workflows/ci.yml/badge.svg)](https://github.com/Dinojan9901/workorderhub/actions/workflows/ci.yml)

A field-service API. A customer reports a fault, a dispatcher creates a work order, a technician is assigned, and the job is finished or cancelled.

**Status:** in progress. Working now: customers, technicians, parts, work orders, a stock ledger with safe reservations, login with roles, an audit trail, and two reports in T-SQL. Next: cloud deployment.

**Built with:** C#, ASP.NET Core on .NET 10, EF Core, SQL Server 2025 in Docker, JWT, xUnit.

## How a work order moves

```mermaid
stateDiagram-v2
    [*] --> New
    New --> Assigned: assign
    Assigned --> InProgress: start
    InProgress --> Completed: complete
    New --> Cancelled: cancel
    Assigned --> Cancelled: cancel
    InProgress --> Cancelled: cancel
    Completed --> [*]
    Cancelled --> [*]
```

Any other move is refused with `409 Conflict` and a message that says why.

## Run it

You need the .NET 10 SDK and Docker. The setup script is for Windows PowerShell.

```powershell
# 1. Create random passwords and a token key (saved outside Git) and start SQL Server
powershell -ExecutionPolicy Bypass -File scripts/setup-local-db.ps1
docker compose up -d --wait

# 2. Create the tables and three demo users
dotnet tool restore
dotnet ef database update --project src/WorkOrderHub.Api
dotnet run --project src/WorkOrderHub.Api --launch-profile http -- seed-users

# 3. Start the API
dotnet run --project src/WorkOrderHub.Api --launch-profile http
```

Open <http://localhost:5092/scalar> to read and try the API.

**To log in:** the demo users are `dispatcher`, `technician` and `manager`. They share one random password. Show it with `dotnet user-secrets list --project src/WorkOrderHub.Api`. Send it to `POST /api/login`, then paste the `accessToken` into the Bearer Token box on the API page.

**To see the reports with data:** load 100,000 made-up jobs. It takes a few minutes.

```powershell
powershell -ExecutionPolicy Bypass -File scripts/load-sample-data.ps1
```

## Who can do what

| Action | Dispatcher | Technician | Manager |
|---|---|---|---|
| See customers, jobs, parts and stock | yes | yes | yes |
| Customers, new job, assign, cancel, history | yes | no | yes |
| Start, complete, reserve parts | any job | only their own job | any job |
| Technicians, parts and prices, new stock | no | no | yes |
| Report: late jobs | yes | no | yes |
| Report: parts cost | no | no | yes |

## Test it

```powershell
# Fast tests: in-memory SQLite, no Docker needed
dotnet test --project tests/WorkOrderHub.Tests

# Tests on the real SQL Server: start Docker first. They use their own database, WorkOrderHub_Tests
dotnet test --project tests/WorkOrderHub.IntegrationTests
```

Every push runs both on GitHub Actions, on a fresh machine with a real SQL Server. A second job builds the Docker image, starts it and checks that it answers: [ci.yml](.github/workflows/ci.yml).

## Docker image

```powershell
docker build -t workorderhub .
```

The image has only the runtime and the app, runs as a normal user and listens on port 8080. It contains no secret. It needs two environment variables: `ConnectionStrings__Default` and `Jwt__Key` (at least 32 characters).

## Who gets the last part?

Twenty requests ask for the last part at the same moment. Only one may get it. The tests were first run without any protection, and then with a SQL Server `rowversion`:

| Test (real SQL Server, 2 Jan 2027) | Without protection | With `rowversion` |
|---|---|---|
| 1 part, 20 requests at once, 5 rounds | 11, 12, 14, 16 and 17 requests got the part; stock down to -16 | 1 request in every round, nineteen `409`, stock 0 |
| 10 parts, 20 requests at once, 3 rounds | 13, 13 and 10 requests got one; stock -3, -3 and 0 | 10 in every round, stock 0 |
| Same job cancelled twice at once, 10 jobs | parts given back twice in all 10; stock 20 instead of 10 | given back once; stock 10 |
| Reserve and cancel at once, 10 jobs | 9 parts stuck on a cancelled job | 0 |
| Two people read a job, then both save | the second silently overwrites the first | the second is refused |

How it works, and the alternatives: [design decision 17](notes/design_decisions.md).

## One index, before and after

The late-jobs report is a T-SQL view, and the monthly parts cost is a stored procedure. One index on `(Status, DueAt)` changed the late-jobs query from reading the whole table to a seek:

| First page of late jobs, 100,002 jobs, 450 of them late | Before | After |
|---|---|---|
| How SQL Server finds them | reads the whole table (Clustered Index Scan) | jumps to the open jobs (Index Seek) |
| Time, runs 2 to 6 | 336 to 536 ms | 30 to 38 ms |
| CPU time, runs 2 to 6 | 321 to 535 ms | 20 to 33 ms |
| Pages read from `WorkOrders` | 1,856 | about 1,395 |

The plans and the reasons, also why the index does not hold all columns: [design decision 19](notes/design_decisions.md).

## Endpoints

| Area | Endpoints |
|---|---|
| Login | `POST /api/login` |
| Customers | `GET`, `POST /api/customers` · `GET`, `PUT /api/customers/{id}` |
| Technicians | `GET`, `POST /api/technicians` · `GET`, `PUT /api/technicians/{id}` |
| Parts | `GET`, `POST /api/parts` · `GET`, `PUT /api/parts/{id}` |
| Stock | `GET`, `POST /api/parts/{id}/stock` (see the stock, receive new parts) |
| Parts of a job | `GET`, `POST /api/work-orders/{id}/parts` (see and reserve) |
| Work orders | `GET`, `POST /api/work-orders` · `GET /api/work-orders/{id}` |
| Reports | `GET /api/reports/late-jobs` · `GET /api/reports/parts-cost?from=2026-01-01&to=2027-01-01` |
| History of a job | `GET /api/work-orders/{id}/history` (who changed what, and when) |
| Status moves | `POST /api/work-orders/{id}/assign`, `/start`, `/complete`, `/cancel` |

Errors use the problem details format (RFC 9457): 400 for a wrong field, 401 without a valid login, 403 when your role may not do it, 404 for an unknown id, 409 when the current state does not allow the request, 429 after too many login tries.

## Where things are

| Folder | What is inside |
|---|---|
| `src/WorkOrderHub.Api/Domain` | The tables as classes, and the status rules |
| `src/WorkOrderHub.Api/Data` | The EF Core context and migrations |
| `src/WorkOrderHub.Api/Services` | The business logic, behind interfaces |
| `src/WorkOrderHub.Api/Controllers` | The endpoints |
| `src/WorkOrderHub.Api/Auth` | Login, tokens and roles |
| `src/WorkOrderHub.Api/Errors` | Turns exceptions into problem details |
| `sql` | Sample data and the measuring script |
| `tests/WorkOrderHub.Tests` | Fast unit and endpoint tests |
| `tests/WorkOrderHub.IntegrationTests` | Many requests at once, and the reports, on the real SQL Server |
| `notes` | [Design decisions](notes/design_decisions.md) and [real bugs](notes/bugs.md) |
