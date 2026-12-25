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
- **Test that now catches it:** none yet. The integration tests in Phase 2 will connect to a real SQL Server.

## 2. The setup script worked in one terminal and failed in another (26 Dec 2026)

- **What happened:** `scripts/setup-local-db.ps1` saved the secret when started from Git Bash, but from a PowerShell window it stopped with "Could not parse the JSON file".
- **How it was found:** by running the script again after fixing bug 1, from a different terminal. A small probe printed the first bytes sent through the pipe: `ef bb bf`, then the JSON.
- **Cause:** those 3 bytes are a UTF-8 byte order mark (BOM). Windows PowerShell 5.1 adds it to piped text when the console uses UTF-8, and `dotnet user-secrets` does not accept it.
- **What changed:** the script switches to UTF-8 without a BOM while it sends the JSON, then puts the old setting back.
- **Test that now catches it:** none automatic. Checked by hand from PowerShell (UTF-8 and code page 437) and Git Bash.
