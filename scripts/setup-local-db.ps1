# Run once after cloning:  powershell -ExecutionPolicy Bypass -File scripts/setup-local-db.ps1
# 1. Creates .env with a random password for the SQL Server container (Git ignores .env).
# 2. Saves the matching connection string in .NET user-secrets, outside the repo.
# 3. Saves a random key for the login tokens and a random password for the demo users there too.
# Nothing secret is printed. To see the demo password:  dotnet user-secrets list --project src/WorkOrderHub.Api
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$envFile = Join-Path $root '.env'
$project = Join-Path $root 'src/WorkOrderHub.Api'

function New-RandomText([int]$byteCount) {
    $bytes = New-Object byte[] $byteCount
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $random.GetBytes($bytes)
    $random.Dispose()
    [System.BitConverter]::ToString($bytes).Replace('-', '').ToLower()
}

if (Test-Path $envFile) {
    # The database keeps its first password, so an existing .env must not be replaced.
    $line = Get-Content $envFile | Where-Object { $_ -like 'MSSQL_SA_PASSWORD=*' } | Select-Object -First 1
    $password = "$line" -replace '^MSSQL_SA_PASSWORD=', ''
    if (-not $password) { throw '.env exists but has no MSSQL_SA_PASSWORD value.' }
    Write-Output '.env already exists: kept its password.'
}
else {
    # The prefix makes sure SQL Server's rule is met: upper case, lower case, digit and symbol.
    $password = 'Wo1-' + (New-RandomText 16)
    [System.IO.File]::WriteAllText($envFile, "MSSQL_SA_PASSWORD=$password`n")
    Write-Output '.env created with a new random password.'
}

# 127.0.0.1, not localhost: Windows tries IPv6 (::1) first, and the container only listens on IPv4.
$connection = "Server=127.0.0.1,1433;Database=WorkOrderHub;User Id=sa;Password=$password;Encrypt=True;TrustServerCertificate=True"
$secrets = @{ 'ConnectionStrings:Default' = $connection }

# Keep an existing key and demo password: the demo users in the database were made with that password.
$existing = dotnet user-secrets list --project $project
if (-not ($existing -match '^Jwt:Key = ')) { $secrets['Jwt:Key'] = New-RandomText 32 }
if (-not ($existing -match '^DemoUsers:Password = ')) { $secrets['DemoUsers:Password'] = New-RandomText 8 }

# Sent through standard input, so the password does not appear in the process list.
# UTF-8 without a BOM: PowerShell 5.1 can add 3 hidden bytes first, and then dotnet cannot read the JSON.
$oldEncoding = [Console]::InputEncoding
try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
    $secrets | ConvertTo-Json | dotnet user-secrets set --project $project | Out-Null
}
finally {
    [Console]::InputEncoding = $oldEncoding
}
if ($LASTEXITCODE -ne 0) { throw 'Could not save the user-secrets.' }
Write-Output "Saved in user-secrets: $(($secrets.Keys | Sort-Object) -join ', ')."
