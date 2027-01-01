# WorkOrderHub

A field-service API. A customer reports a fault, a dispatcher creates a work order, a technician is assigned, and the job is finished or cancelled.

**Status:** in progress. Working now: customers, technicians, parts, work orders, a stock ledger, login with roles, and an audit trail. Next: safe reservations when many people ask at once, reports and cloud deployment.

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
dotnet test
```

The tests use an in-memory SQLite database, so they do not need Docker.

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
| `tests/WorkOrderHub.Tests` | Unit and endpoint tests |
| `notes` | [Design decisions](notes/design_decisions.md) and [real bugs](notes/bugs.md) |
