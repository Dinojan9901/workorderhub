# Fills the local database with made-up jobs for the reports. Run it once, after the migrations:
#   powershell -ExecutionPolicy Bypass -File scripts/load-sample-data.ps1
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

docker compose cp sql/sample-data.sql db:/tmp/sample-data.sql
if ($LASTEXITCODE -ne 0) { throw 'Could not copy the file. Is the database running? docker compose up -d --wait' }

# The password is already inside the container, so it is read there and not written here.
docker compose exec -T db sh -c 'SQLCMDPASSWORD=$MSSQL_SA_PASSWORD /opt/mssql-tools18/bin/sqlcmd -C -I -b -S localhost -U sa -d WorkOrderHub -W -i /tmp/sample-data.sql'
if ($LASTEXITCODE -ne 0) { throw 'The sample data was not loaded.' }
