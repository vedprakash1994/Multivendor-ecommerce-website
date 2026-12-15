# Starts the whole Marketlane stack for local development:
# Docker containers, database migrations, the API and the Angular app (each in its own window).
# Status is written to .local-setup/run-status.txt (git-ignored).
# Native tools (docker, dotnet, npm) write progress to stderr; failures are detected by exit code instead.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$status = Join-Path $root '.local-setup\run-status.txt'
New-Item -ItemType Directory -Force (Split-Path $status) | Out-Null
function Log($text) { $line = "$(Get-Date -Format 'HH:mm:ss') $text"; Write-Host $line; Add-Content $status $line }
Set-Content $status "Marketlane run started $(Get-Date)"

function Wait-Port($port, $minutes, $hostName = '127.0.0.1') {
    $deadline = (Get-Date).AddMinutes($minutes)
    while ((Get-Date) -lt $deadline) {
        if (Test-NetConnection $hostName -Port $port -InformationLevel Quiet -WarningAction SilentlyContinue) { return $true }
        Start-Sleep -Seconds 3
    }
    return $false
}

try {
    Set-Location $root

    # 1. Docker
    foreach ($dockerHome in @((Join-Path $env:ProgramFiles 'Docker\Docker'), (Join-Path $env:LOCALAPPDATA 'Programs\DockerDesktop'), (Join-Path $env:LOCALAPPDATA 'Docker'))) {
        $bin = Join-Path $dockerHome 'resources\bin'
        if (Test-Path $bin) { $env:Path = "$bin;$env:Path" }
        $exe = Join-Path $dockerHome 'Docker Desktop.exe'
        if ((Test-Path $exe) -and -not $desktop) { $desktop = $exe }
    }
    docker info --format '{{.ServerVersion}}' *> $null
    if ($LASTEXITCODE -ne 0) {
        if (-not $desktop) { throw 'Docker Desktop was not found.' }
        Log 'Starting Docker Desktop...'
        Start-Process $desktop
        $deadline = (Get-Date).AddMinutes(4)
        do { Start-Sleep 5; docker info --format '{{.ServerVersion}}' *> $null } while ($LASTEXITCODE -ne 0 -and (Get-Date) -lt $deadline)
        if ($LASTEXITCODE -ne 0) { throw 'Docker engine did not start within 4 minutes.' }
    }
    Log 'OK Docker engine running'

    # 2. Containers
    docker compose up -d 2>&1 | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw 'docker compose up failed.' }
    $sqlPort = 1433
    $envLine = Get-Content (Join-Path $root '.env') | Where-Object { $_ -match '^MSSQL_PORT=(\d+)' } | Select-Object -First 1
    if ($envLine -match '(\d+)$') { $sqlPort = [int]$Matches[1] }
    if (-not (Wait-Port $sqlPort 3)) { throw "SQL Server did not open port $sqlPort." }
    Start-Sleep 10   # SQL Server accepts connections a little after the port opens
    Log "OK Containers up (SQL Server on port $sqlPort)"

    # 3. Database migrations
    dotnet tool restore | Out-Null
    # EF tooling reads the connection string from the environment; the API itself reads it from user secrets.
    $secretLine = dotnet user-secrets list --project src/Marketplace.Api 2>$null | Where-Object { $_ -like 'ConnectionStrings:MarketplaceDb = *' } | Select-Object -First 1
    if (-not $secretLine) { throw 'No ConnectionStrings:MarketplaceDb in user secrets. Run dev-setup.cmd once first.' }
    $env:ConnectionStrings__MarketplaceDb = $secretLine -replace '^ConnectionStrings:MarketplaceDb = ', ''
    $migrateLog = Join-Path $root '.local-setup\run-migrate.txt'
    dotnet ef database update --project src/Marketplace.Infrastructure --startup-project src/Marketplace.Api *> $migrateLog
    if ($LASTEXITCODE -ne 0) { throw 'Database migration failed (see .local-setup\run-migrate.txt).' }
    Log 'OK Database migrated'

    # 4. Angular packages (Bootstrap was added)
    Push-Location (Join-Path $root 'marketplace-web')
    npm install --no-audit --no-fund 2>&1 | Select-Object -Last 2 | ForEach-Object { Write-Host $_ }
    Pop-Location
    Log 'OK npm packages installed'

    # 5. API and Angular, each in its own window
    if (-not (Test-NetConnection 127.0.0.1 -Port 5001 -InformationLevel Quiet -WarningAction SilentlyContinue)) {
        Start-Process powershell -WorkingDirectory $root -ArgumentList '-NoExit', '-Command', "`$Host.UI.RawUI.WindowTitle='Marketlane API'; dotnet run --project src/Marketplace.Api"
    }
    if (-not (Test-NetConnection localhost -Port 4200 -InformationLevel Quiet -WarningAction SilentlyContinue)) {
        Start-Process powershell -WorkingDirectory (Join-Path $root 'marketplace-web') -ArgumentList '-NoExit', '-Command', "`$Host.UI.RawUI.WindowTitle='Marketlane Angular'; npm start"
    }
    if (-not (Wait-Port 5001 4)) { throw 'The API did not start on port 5001 (see the Marketlane API window).' }
    Log 'OK API running on http://localhost:5001'
    if (-not (Wait-Port 4200 4 'localhost')) { throw 'Angular did not start on port 4200 (see the Marketlane Angular window).' }
    Log 'OK Angular running on http://localhost:4200'

    # 6. Admin login (from .NET user secrets)
    $secrets = dotnet user-secrets list --project src/Marketplace.Api 2>$null
    $email = ($secrets | Where-Object { $_ -like 'DevSeed:AdminEmail = *' }) -replace '^DevSeed:AdminEmail = ', ''
    $pass = ($secrets | Where-Object { $_ -like 'DevSeed:AdminPassword = *' }) -replace '^DevSeed:AdminPassword = ', ''
    Log "ADMIN_EMAIL $email"
    Log "ADMIN_PASSWORD $pass"
    Log 'DONE'
}
catch {
    Log "FAILED $($_.Exception.Message)"
    exit 1
}
