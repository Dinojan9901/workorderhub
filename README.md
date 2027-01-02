# WorkOrderHub

A field-service API. A customer reports a fault, a dispatcher creates a work order, a technician is assigned, and the job is finished or cancelled.

**Status:** in progress. Working now: customers, technicians, parts, work orders, a stock ledger with safe reservations, login with roles, and an audit trail. Next: reports in SQL and cloud deployment.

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

## Who can do what

| Action | Dispatcher | Technician | Manager |
|---|---|---|---|
| See customers, jobs, parts and stock | yes | yes | yes |
| Customers, new job, assign, cancel, history | yes | no | yes |
| Start, complete, reserve parts | any job | only their own job | any job |
| Technicians, parts and prices, new stock | no | no | yes |

## Test it

```powershell
# Fast tests: in-memory SQLite, no Docker needed
dotnet test --project tests/WorkOrderHub.Tests

# Tests on the real SQL Server: start Docker first. They use their own database, WorkOrderHub_Tests
dotnet test --project tests/WorkOrderHub.IntegrationTests
```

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
| History of a job | `GET /api/work-orders/{id}/history` (who changed what, and when) |
| Status moves | `POST /api/work-orders/{id}/assign`, `/start`, `/complete`, `/cancel` |

Errors use the problem details format (RFC 9457): 400 for a wrong field, 401 without a valid login, 403 when your role may not do it, 404 for an unknown id, 409 when the current state does not allow the request.

## Where things are

| Folder | What is inside |
|---|---|
| `src/WorkOrderHub.Api/Domain` | The tables as classes, and the status rules |
| `src/WorkOrderHub.Api/Data` | The EF Core context and migrations |
| `src/WorkOrderHub.Api/Services` | The business logic, behind interfaces |
| `src/WorkOrderHub.Api/Controllers` | The endpoints |
| `src/WorkOrderHub.Api/Auth` | Login, tokens and roles |
| `src/WorkOrderHub.Api/Errors` | Turns exceptions into problem details |
| `tests/WorkOrderHub.Tests` | Fast unit and endpoint tests |
| `tests/WorkOrderHub.IntegrationTests` | Many requests at once, on the real SQL Server |
| `notes` | [Design decisions](notes/design_decisions.md) and [real bugs](notes/bugs.md) |
