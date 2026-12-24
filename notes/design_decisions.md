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
