# Design decisions

One entry per real choice: what we chose, the alternative, and why.

## 1. .NET 10, not .NET 11 (24 Dec 2026)

- **Chose:** .NET 10, pinned in `global.json` to any 10.0.x SDK. Microsoft packages stay on 10.0.x.
- **Alternative:** .NET 11, which is newer.
- **Why:** .NET 10 is the long-term support release. Without the pin, `dotnet add package` can pick version 11 packages, which may not support .NET 10.

## 2. Controllers, not minimal APIs (24 Dec 2026)

- **Chose:** controller classes with `[ApiController]`.
- **Alternative:** minimal APIs (`app.MapGet(...)`), which are shorter. The C# starter I studied uses them.
- **Why:** the API has four areas (customers, technicians, parts, work orders), and one controller per area keeps them apart. `[ApiController]` also returns a 400 with problem details when validation fails, without extra code. It is close to Spring's `@RestController`.
- **Cost:** a bit more code per endpoint.

## 3. One API project with folders, not four layered projects (24 Dec 2026)

- **Chose:** `src/WorkOrderHub.Api` with folders such as `Domain`, `Data`, `Services` and `Controllers`, plus one test project.
- **Alternative:** Clean Architecture with separate Domain, Application, Infrastructure and Api projects.
- **Why:** the app is small. Interfaces already let me swap and test the services; more projects would add files without adding safety.
- **When I would change it:** if a second app (for example a worker or the MCP server) needs the same business rules, I would move them into a shared project.

## 4. xUnit v3 on Microsoft Testing Platform (24 Dec 2026)

- **Chose:** the `xunit.v3` package, with the runner set in `global.json`.
- **Alternative:** `xunit` 2.9.3, which the built-in `dotnet new xunit` template gives with this SDK.
- **Why:** v3 is the current version. `[Fact]`, `[Theory]` and `Assert` work the same way.
- **Watch out:** the old `dotnet test --filter` syntax does not work with this runner.

## 5. SQL Server 2025 in Docker, with a pinned version (25 Dec 2026)

- **Chose:** the official SQL Server 2025 Linux image, pinned to one exact version in `compose.yaml`, with a 2 GB memory limit.
- **Alternative:** installing SQL Server Express or LocalDB on Windows, or using the `2025-latest` tag.
- **Why:** one command gives the same database on any PC and in CI. A pinned version does not change by surprise, while `latest` can.
- **Secrets:** a script makes a random password. It goes into `.env` for the container and into .NET user-secrets for the API. Neither is in Git.
- **Known shortcut:** the API logs in locally as `sa`, the administrator. That is fine on my own PC, but in Azure it needs its own login with fewer rights.

## 6. Status rules in one small class (26 Dec 2026)

- **Chose:** `WorkOrderStatusRules` holds a table of allowed moves behind the interface `IWorkOrderStatusRules`. 6 of the 25 pairs are allowed.
- **Alternative:** `if` checks inside each service method, or a state machine library.
- **Why:** the rule is in one place and is tested without a database. A new status is a change to one table. Five statuses do not need a library.
- **Choices inside the rule:** a job can be cancelled until it is completed, because customers cancel early all the time. A job never goes back to New: if the technician is sick, the technician changes and the status stays Assigned. A move to the same status is not a move.

## 7. The four tables (26 Dec 2026)

- **No stock number on Part.** Stock will be the sum of a list of movements (Phase 2). A number that anyone can edit cannot explain how it got there.
- **Status is saved as text** (`InProgress`), not as a number. It takes a little more space, but anyone reading the table understands it, and adding a status in the middle of the enum cannot change old rows.
- **Nothing is deleted.** A technician who leaves is set to inactive. The database also refuses to delete a customer or technician who has jobs (`Restrict`), because old jobs need them.
- **All times are UTC.** `datetime2` does not remember the time zone, so a converter marks times as UTC when they are read. Without it the JSON has no `Z`, and a browser would show the wrong hour.
- **Money is `decimal(18,2)`**, never `double`, which cannot store 0.10 exactly.

## 8. SQLite in memory for fast tests (26 Dec 2026)

- **Chose:** a real SQLite database in memory for service and endpoint tests.
- **Alternative:** EF Core's InMemory provider, or SQL Server for every test.
- **Why:** SQLite checks unique indexes and foreign keys; the InMemory provider does not. It needs no Docker, so the tests are quick.
- **What it cannot prove:** SQL Server's own behaviour, such as locking and `rowversion`. Those tests need the real SQL Server and come with parts reservation.

## 9. Services throw, one handler answers (26 Dec 2026)

- **Chose:** services throw small exceptions (`NotFoundException`, `ConflictException`, `InvalidFieldException`), and `ApiExceptionHandler` turns them into problem details.
- **Alternative:** services return a result object, and every controller method picks the status code.
- **Why:** controllers stay one line long, services know nothing about HTTP, and every error looks the same. It is like `@RestControllerAdvice` in Spring.
- **Which code when:** 404 if the id in the URL does not exist, 400 if a field in the body is wrong, 409 if the request is fine but the current state does not allow it.

## 10. The unique index decides, not the check before it (26 Dec 2026)

- **Chose:** look for the part number first to give a friendly 409, and also turn the database's unique index error into the same 409.
- **Why both:** two requests at the same moment can both pass the first check. Only the database sees both, so its index makes the final decision. This is the same idea as the exclusion constraint in my LendLot project.
- **Checked on the real SQL Server (26 Dec 2026):** 20 requests for the same new part number at the same moment, 3 rounds. Each round gave one 201 and nineteen 409, and one saved row. Over the 3 rounds, 3 requests passed the first check and were stopped only by the index.

## 11. One URL for each status move (26 Dec 2026)

- **Chose:** `POST /api/work-orders/5/assign`, `/start`, `/complete` and `/cancel`.
- **Alternative:** one `PUT` or `PATCH` where the client sends any status.
- **Why:** each move needs different data and has different effects: assign needs a technician, complete saves the finish time. Later each one can have its own role, for example only a dispatcher may assign. All moves still pass through one method that asks the status rules.

## 12. The clock comes from outside (26 Dec 2026)

- **Chose:** `TimeProvider`, which is built into .NET, passed to the service.
- **Alternative:** calling `DateTime.UtcNow` inside the service.
- **Why:** a test can choose the time, so "the due date must be in the future" gives the same result every day.

## 13. Stock is a list of movements, like a bank statement (31 Dec 2026)

- **Chose:** a `StockMovements` table. Each row is plus (received, released) or minus (reserved). The stock of a part is the sum of its rows.
- **Alternative:** one `Quantity` column on the part that goes up and down.
- **Why:** a single number cannot explain itself. With the list I can answer "where did the 3 motors go?", because each row has the job and the time. Rows are added, never changed: the properties are `init`, so the code cannot edit a saved row.
- **Cost:** reading the stock means adding up rows. That is fine for a small company. With millions of rows I would also keep a running total and check it against the list.
- **The price is copied onto each row.** If the price of a part goes up next month, the cost of an old job must not change.
- **Cancel gives the parts back with new plus rows.** The old minus rows stay. The status and the new rows are saved by one `SaveChanges`, so both happen or neither does.
- **Not built:** giving back one part from a job that goes on. Today only a cancel gives parts back.

## 14. Login with our own JWT (2 Jan 2027)

- **Chose:** `POST /api/login` checks the password and gives a signed token (JWT) for one hour. Every other request must bring the token.
- **Alternative:** an identity provider with OpenID Connect, for example Microsoft Entra ID. Microsoft's guide says not to make your own access tokens except for testing or a closed system.
- **Why:** this is a closed system: one API makes the tokens and the same API is the only one that reads them. It also shows how a token works. **For a real company I would use Entra ID**, which also gives reset, lock-out and two-step login.
- **One secret key (HMAC-SHA256), not a key pair.** Microsoft's guide prefers a key pair, because then other services can check a token without being able to make one. Here there is no other service.
- **Passwords are saved as a hash** made by ASP.NET Core's `PasswordHasher`. I did not write my own hashing.
- **A wrong password and an unknown user give the same 401.** A different message would tell an attacker which names exist.
- **Closed by default.** The fallback policy asks for a login on every endpoint without a label. Forgetting a label makes an endpoint too strict, never open. A test checks that only the login and `/health` are open.
- **Side effect:** without a login, an unknown URL gives 401 and not 404. That also hides which URLs exist.
- **Known limits:** a token works until it expires, up to one hour after a technician leaves. There is no limit on login tries yet; that must be added before the API goes online. Users are made by a command (`seed-users`), not by an endpoint.

## 15. Three roles, and one check that a role cannot do (2 Jan 2027)

| Action | Dispatcher | Technician | Manager |
|---|---|---|---|
| See customers, jobs, parts and stock | yes | yes | yes |
| Customers, new job, assign, cancel, history | yes | no | yes |
| Start, complete, reserve parts | any job | only their own job | any job |
| Technicians, parts and prices, new stock | no | no | yes |

- **Chose:** `[Authorize(Roles = ...)]` on the controllers for the simple rules, and `JobAccess.Check` in the services for "only their own job".
- **Why two places:** a role is in the token, so the framework can check it before our code runs. "Is this your job?" needs the job from the database, so the service asks it after loading the job.
- **Alternative:** ASP.NET Core's resource-based authorization (`IAuthorizationService` with a handler). It does the same with more classes. For one rule, one method is easier to read.
- **The office can start and complete any job**, because a technician may have no internet and phone the office.
- **Every technician can see all jobs.** In a small company they help each other. In a bigger one I would show only their own.

## 16. The audit trail is written by one interceptor (2 Jan 2027)

- **Chose:** an EF Core interceptor that runs before every save and writes one `AuditEntries` row for each changed value: what, old value, new value, who and when.
- **Alternative:** each service writes its own line. Then one forgotten line means a hole in the trail, and nobody notices.
- **Other alternatives:** SQL Server can keep old versions of a row by itself (temporal tables). That shows what changed, but not which user of the API did it, because the API uses one database login for everybody.
- **Same transaction.** The audit rows are saved together with the change. There is never a change without its line, or a line without its change.
- **Opt-in.** Only classes with the `IAudited` label are written: customers, technicians, parts and work orders. `User` has no label, so a password hash never lands in the trail. A test checks this.
- **Values are compared**, so saving the same values again writes nothing.
- **New rows are not in the trail.** A work order and a stock line each have `CreatedBy` and `CreatedAt` instead.
- **Known limits:** commands that go around the change tracker (`ExecuteUpdate` or plain SQL) write no line, so this project does not use them for changes. Old phone numbers and addresses stay in the trail, so a real company must decide how long to keep them.

## 17. `rowversion` decides who gets the last part (2 Jan 2027)

- **The problem:** two requests both count 1 part, both think "yes", and both take it. The same happens when two people change one job.
- **Chose:** optimistic concurrency. `Parts` and `WorkOrders` have a `rowversion` column, a number that SQL Server changes at every update. EF Core adds "and only if the version is still the one I read" to each `UPDATE`. If nobody matches, nothing is saved.
- **A stock line does not change the part row**, so its version would stay the same. The reservation therefore saves one value of the part and of the job again, without changing it. That is enough for SQL Server to check the old version and give a new one.
- **The order matters:** read the part with its version first, then count the stock. The other way round, somebody could take a part between the count and the read, and nobody would notice.
- **Why the job too:** somebody may cancel the job at the same moment. Without it, a cancelled job could keep a part forever.
- **After a conflict** the service starts again with fresh numbers, at most 5 times. Most requests then see "0 left" and get a clear 409. Status changes are not repeated: the person gets a 409 and must look again.

| Test (real SQL Server, 2 Jan 2027) | Without protection | With `rowversion` |
|---|---|---|
| 1 part, 20 requests at once, 5 rounds | 11, 12, 14, 16 and 17 requests got the part; stock down to -16 | 1 request in every round, nineteen `409`, stock 0 |
| 10 parts, 20 requests at once, 3 rounds | 13, 13 and 10 requests got one; stock -3, -3 and 0 | 10 in every round, stock 0 |
| Same job cancelled twice at once, 10 jobs | parts given back twice in all 10; stock 20 instead of 10 | given back once; stock 10 |
| Reserve and cancel at once, 10 jobs | 9 parts stuck on a cancelled job | 0 |
| Two people read a job, then both save | the second silently overwrites the first | the second is refused |

- **Alternative: a row lock.** Lock the part row first (`UPDLOCK` in SQL Server, `SELECT ... FOR UPDATE` in PostgreSQL), then count. The others wait in a queue instead of trying again. I used a row lock in LendLot. It is better when many people want the same row all day. `rowversion` is better when conflicts are rare, because nobody waits. A spare part at a small company is rarely wanted twice in the same second.
- **Alternative: let the database refuse it with a constraint.** In LendLot an exclusion constraint stops two bookings that overlap. SQL Server has no exclusion constraint, and "the sum must not be below zero" covers many rows, which a normal `CHECK` cannot see.
- **Known limits:** with very many requests for one part, a request can lose 5 times and get a 409 although parts are left; the client can try again. And the version is not sent to the client: if a screen was opened 10 minutes ago, the API cannot know that. For that, the version would go out as an `ETag` and come back in `If-Match`.

## 18. Two reports written in SQL: a view and a stored procedure (2 Jan 2027)

- **`dbo.LateJobs` is a view:** a saved `SELECT` with a name. The API, and later Power BI, read it like a table, so "late" means the same thing everywhere: still open, and the due date has passed.
- **`dbo.MonthlyPartsCost` is a stored procedure:** it takes a start and an end date and returns one row for each month.
- **Alternative:** write both as LINQ in C#. EF Core could do it. But a report tool cannot call C#, and the rule would then be written twice.
- **Cost:** the SQL lives in a migration and the compiler does not check it. So both are tested on the real SQL Server.
- **Only completed jobs count for the cost**, in the month they were finished. The parts of an open job may still come back. The price is the one saved on the stock line, not today's price.
- **The end date is not included.** 2026 is `2026-01-01` to `2027-01-01`. With "up to 31 December" it is easy to lose everything after midnight on the last day. A test uses the last second of January and the first second of February.
- **Known limits:** months are counted in UTC, so a job finished in Sri Lanka on the 1st between 00:00 and 05:30 lands in the month before. `DaysLate` counts midnights in UTC, not full 24 hours. The procedure needs about 2 seconds for a year on my laptop; for a report that is fine.

## 19. One index for the open jobs, measured before and after (2 Jan 2027)

- **The problem:** to show 20 late jobs, SQL Server read all 100,000 jobs, and almost all of them are finished.
- **Chose:** an index on `(Status, DueAt)`. It is like a phone book sorted by status and then by date.
- **Why this order:** first the column with "equals" (`Status`), then the one with "less than" (`DueAt`). The other way round, SQL Server would read every old date and throw away the finished jobs.

| First page of late jobs, 100,002 jobs, 450 of them late | Before | After |
|---|---|---|
| How SQL Server finds them | reads the whole table (Clustered Index Scan) | jumps to the open jobs (Index Seek) |
| Time, runs 2 to 6 | 336 to 536 ms | 30 to 38 ms |
| CPU time, runs 2 to 6 | 321 to 535 ms | 20 to 33 ms |
| Pages read from `WorkOrders` | 1,856 | about 1,395 |

Measured with [measure-late-jobs.sql](../sql/measure-late-jobs.sql). The real plans are in [plans](plans): open the `.sqlplan` files in SSMS or in VS Code with the SQL Server extension.

- **Why are the pages not much fewer?** The index has only the status, the date and the id. For the other columns SQL Server goes back to the table once for each of the 450 late jobs, and each time costs about 3 pages. It is still more than ten times faster, because it looks at 450 rows and not at 100,000.
- **Alternative: put all columns into the index (`INCLUDE`).** Tried it: 16 pages and 4 to 26 ms. But that index is 8.0 MB, twice as big as the one I chose (3.9 MB) and more than half of the table (14.5 MB). Every new job would be written twice. 30 ms is fast enough.
- **The price of an index:** every insert and every status change must update it too. So there is one, for a question that is asked all day, and not one for each column.

## 20. The image is built in two stages and contains no secret (2 Jan 2027)

- **Chose:** a Dockerfile with two stages. The first has the compiler and builds the app. The second has only the ASP.NET Core runtime and the finished files: 458 MB. The build image alone is 1.3 GB.
- **Alternative:** the .NET SDK can make an image without a Dockerfile (`dotnet publish /t:PublishContainer`). It is shorter, but a Dockerfile shows every step and works the same way for other languages.
- **Not root:** the app runs as the normal user that Microsoft's image already has.
- **`.dockerignore` hides everything and then names what Docker may see.** The usual way is to list the bad files, but then a forgotten one goes in. Here a forgotten file stays out. This folder has a `.env` with a real password.
- **Settings come from outside** as environment variables when the container starts. Everybody who has an image can read everything in it.
- **Base images use the tag `10.0`**, not one exact build. A new build then gets the security fixes of that month. The cost: two builds on different days are not exactly the same.

## 21. GitHub Actions uses the same compose file and a real SQL Server (2 Jan 2027)

- **Chose:** two jobs that run at the same time. One builds and runs all tests, the other builds the image, starts it and checks two answers: `/health` works, and the API says 401 without a login.
- **Why a real SQL Server:** the most important tests need `rowversion`, a view and a procedure. SQLite has none of them.
- **Why `compose.yaml`:** the same SQL Server version and settings as on my PC, written down in one place.
- **Alternative: a service container** in the workflow file. It needs the password in the file or saved at GitHub. With compose, the workflow makes a new random password for each run.
- **Alternative: Testcontainers,** a library that starts the database from the test code. Good for bigger teams. Here it would be one more thing to learn and explain.
- **The workflow may only read the code** (`permissions: contents: read`).

## 22. Ready for the internet: a login limit and a patient database connection (2 Jan 2027)

- **Login limit:** 10 tries a minute for each internet address, then `429`. It uses the rate limiter that is part of ASP.NET Core.
- **For each address, not for each user name.** Otherwise anybody could lock out the manager by typing wrong passwords.
- **Behind a proxy** every request seems to come from the same address. So in the cloud the app must read `X-Forwarded-For`, with the setting `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Only the last address in it counts, because the proxy writes that one. A test sends a false address in front.
- **Known limits:** people in one office share one address and one counter. An attacker with many addresses gets more tries. The counter is in memory, so with two copies of the app each one counts alone.
- **Retry:** the free Azure database sleeps when nobody uses it, and the first request fails while it wakes up. EF Core now waits and tries again, at most 6 times, and only for errors that go away by themselves.
- **Known limit of the retry:** if the connection breaks exactly after the database saved, but before the answer arrived, the app cannot know that it was saved. A reservation could then be made twice. It is very rare. The full answer would be a request number from the client that the database accepts only once.
- **`/health` does not ask the database.** Each question would keep the free database awake and use up its free time.
