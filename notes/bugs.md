# Bugs

Only real bugs. For each one: what happened, how I found it, what I changed.

Copy this block for each new bug:

## Short title (date)

- **What happened:**
- **How I found it:**
- **Cause:**
- **What I changed:**
- **Test that now catches it:**

## 1. SQL Server was healthy, but Windows could not connect (25 Dec 2026)

- **What happened:** the container was healthy and `SELECT @@VERSION` worked inside it, but a login from Windows with the saved connection string failed with error 1225 (connection refused).
- **How it was found:** by testing the real connection string from Windows before the commit, not only inside the container. A wrong password gave the same error, so the password was not the cause. Then each address was tested alone: `127.0.0.1` was open, `::1` was refused.
- **Cause:** the connection string said `localhost`. Windows resolves that to the IPv6 address `::1` first, but `compose.yaml` opens the port only on the IPv4 address `127.0.0.1`.
- **What changed:** the setup script now writes `Server=127.0.0.1,1433`. The port stays closed to the network.
- **Test that now catches it:** the SQL Server tests (added 2 Jan 2027) use the same connection string.

## 2. The setup script worked in one terminal and failed in another (26 Dec 2026)

- **What happened:** `scripts/setup-local-db.ps1` saved the secret when started from Git Bash, but from a PowerShell window it stopped with "Could not parse the JSON file".
- **How it was found:** by running the script again after fixing bug 1, from a different terminal. A small probe printed the first bytes sent through the pipe: `ef bb bf`, then the JSON.
- **Cause:** those 3 bytes are a UTF-8 byte order mark (BOM). Windows PowerShell 5.1 adds it to piped text when the console uses UTF-8, and `dotnet user-secrets` does not accept it.
- **What changed:** the script switches to UTF-8 without a BOM while it sends the JSON, then puts the old setting back.
- **Test that now catches it:** none automatic. Checked by hand from PowerShell (UTF-8 and code page 437) and Git Bash.

## 3. SQL Server was killed at every stop instead of shutting down (26 Dec 2026)

- **What happened:** after `docker compose stop`, the container showed exit code 137, which means it was killed.
- **How it was found:** by looking at the exit code of the stopped container, not only at the word "Stopped". `OOMKilled` was false, so memory was not the reason.
- **First idea, which was wrong:** Docker waits only 10 seconds, so the wait was raised to 60. It was still killed, now after 67 seconds, and the log had no shutdown message.
- **Cause:** the image starts a Bash script as the main process, and the script starts SQL Server in the background. Docker sends the stop signal only to the main process, and the script does not pass it on.
- **What changed:** `compose.yaml` starts `sqlservr` directly with `entrypoint`. Stopping now takes 2 seconds and gives exit code 0.
- **What we lose:** the script's own start-up steps, such as custom setup scripts. This project does not use them.
- **Test that now catches it:** none automatic. Check by hand: `docker inspect -f "{{.State.ExitCode}}" workorderhub-db-1` must print 0 after a stop.

## 4. The login package brought in a library with a known security hole (2 Jan 2027)

- **What happened:** after adding the JWT package, the build showed warning NU1903: `Microsoft.Bcl.Cryptography` 10.0.2 has a known high severity problem (CVE-2026-128145). Special JSON input can use so much CPU that the API stops answering.
- **How it was found:** NuGet compares every package with a public list of security problems and prints a warning in the build.
- **Cause:** our code does not use this library. `dotnet nuget why` showed the way in: the JWT package needs `Microsoft.IdentityModel.Tokens` 8.19.2, and that one asks for 10.0.2. NuGet takes the version that is asked for, not the newest one.
- **What changed:** one extra line in the project file asks for the fixed version, 10.0.16. The .NET runtime on this PC was already 10.0.16, which has the same fix.
- **Test that now catches it:** the build prints the warning again if a package has a known problem. It does not stop the build, because then a new entry in the public list could break it on any day.

## 5. Two test classes deleted each other's database (2 Jan 2027)

- **What happened:** the first run of the SQL Server tests failed with "Cannot drop database because it is currently in use" and "Database already exists".
- **How it was found:** the tests were expected to fail that day, because the protection was not built yet. But the messages were about the database and not about the stock, so they were failing for the wrong reason.
- **Cause:** xUnit runs test classes side by side. Both classes asked for the shared API at the same moment, before it was ready, so it was started twice. Each start deletes and creates the test database.
- **What changed:** the tests in this project run one after the other (`ParallelMode.None`). That is also more honest: 20 requests at once must not be mixed with the requests of another test.
- **What it taught:** read why a test fails, also when you expect it to fail.
- **Test that now catches it:** the SQL Server tests themselves. They cannot pass if the database disappears.

## 6. The "same" sample data was different each time (2 Jan 2027)

- **What happened:** the script for the sample data said that each run makes the same data. The first load had 93,420 stock lines and the next one 93,764.
- **How it was found:** the late-jobs report showed "Sample job 1000" with the id 73008. The ids were not in the order of the job numbers.
- **Cause:** an `INSERT ... SELECT` without `ORDER BY` may give out the ids in any order. Later steps of the script counted with these ids.
- **What changed:** every `INSERT` has an `ORDER BY`. The script was then loaded into two databases, and a checksum over all rows was the same in both. The first measurements were thrown away and made again.
- **Test that now catches it:** none automatic. The check by hand is the checksum.
