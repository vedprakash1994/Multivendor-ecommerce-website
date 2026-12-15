# Local development setup and smoke test for Marketlane.
# Starts Docker services, fixes vulnerable packages, applies migrations, stores local
# secrets in .NET User Secrets, builds API + Angular, then runs role/authorization checks.
# Writes a log to .local-setup\setup-log.txt (git-ignored). Never prints passwords.

$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$logDir = Join-Path $root '.local-setup'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir 'setup-log.txt'
Set-Content -Path $log -Value ("Marketlane dev setup started {0}" -f (Get-Date -Format 's'))
$apiProject = 'src/Marketplace.Api'
$apiProcess = $null
$failures = 0

function Write-Step([string]$message) {
    $line = "[{0}] {1}" -f (Get-Date -Format 'HH:mm:ss'), $message
    Write-Host $line -ForegroundColor Cyan
    Add-Content -Path $log -Value $line
}

function Write-Result([string]$name, [bool]$ok, [string]$detail) {
    $status = 'FAIL'
    if ($ok) { $status = 'PASS' } else { $script:failures++ }
    $line = "RESULT $status | $name | $detail"
    if ($ok) { Write-Host $line -ForegroundColor Green } else { Write-Host $line -ForegroundColor Red }
    Add-Content -Path $log -Value $line
}

function Invoke-Logged([string]$File, [string[]]$Arguments, [switch]$Quiet) {
    $output = & $File @Arguments 2>&1 | Out-String
    $code = $LASTEXITCODE
    if (-not $Quiet) { Add-Content -Path $log -Value $output }
    return @{ Code = $code; Output = $output }
}

function New-StrongPassword {
    $chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] 20
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $value = -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
    return $value + 'Aa7!'
}

function Test-PortFree([int]$Port) {
    $listener = $null
    try {
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Port)
        $listener.Start()
        return $true
    } catch { return $false } finally { if ($listener) { $listener.Stop() } }
}

function Get-OurContainerPort([string]$Container, [int]$ContainerPort) {
    $mapped = Invoke-Logged docker @('port', $Container, "$ContainerPort/tcp") -Quiet
    if ($mapped.Code -eq 0 -and $mapped.Output -match ':(\d+)') { return [int]$Matches[1] }
    return 0
}

function Get-ForeignListeners([int]$Port) {
    $dockerNames = @('com.docker.backend', 'wslrelay', 'vpnkit', 'docker', 'com.docker.proxy', 'dockerd')
    $owners = @(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        ForEach-Object { (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName } |
        Where-Object { $_ -and ($dockerNames -notcontains $_) } | Sort-Object -Unique)
    return ($owners -join ', ')
}

function Test-TcpConnect([int]$Port) {
    $client = New-Object System.Net.Sockets.TcpClient
    try { $task = $client.ConnectAsync('127.0.0.1', $Port); return ($task.Wait(3000) -and $client.Connected) }
    catch { return $false } finally { $client.Dispose() }
}

function Select-HostPort([string]$EnvKey, [int]$DefaultPort, [string]$Container, [int]$ContainerPort, [hashtable]$DotEnv, [string]$EnvFile) {
    $current = $DefaultPort
    if ($DotEnv[$EnvKey]) { $current = [int]$DotEnv[$EnvKey] }
    $ours = Get-OurContainerPort $Container $ContainerPort
    $foreign = Get-ForeignListeners $current
    if ($foreign) { Write-Step "Port $current is also used by: $foreign" }
    if ((-not $foreign) -and ($ours -eq $current -or (Test-PortFree $current))) { return $current }
    $port = $current + 1
    while (-not (Test-PortFree $port)) { $port++ }
    Write-Step "Port $current is used by another program; using $port for $Container"
    $lines = @(Get-Content $EnvFile | Where-Object { $_ -notmatch "^\s*$EnvKey\s*=" })
    Set-Content -Path $EnvFile -Value ($lines + "$EnvKey=$port")
    $DotEnv[$EnvKey] = "$port"
    return $port
}

function Get-Status([string]$Method, [string]$Url, [hashtable]$Headers, [string]$Body) {
    try {
        $params = @{ Uri = $Url; Method = $Method; Headers = $Headers; UseBasicParsing = $true; ContentType = 'application/json' }
        if ($Body) { $params.Body = $Body }
        $response = Invoke-WebRequest @params
        return @{ Code = [int]$response.StatusCode; Content = $response.Content }
    } catch {
        if ($_.Exception.Response) { return @{ Code = [int]$_.Exception.Response.StatusCode; Content = '' } }
        return @{ Code = -1; Content = $_.Exception.Message }
    }
}

try {
    # 1. Docker engine
    Write-Step 'Checking Docker engine'
    $dockerHomes = @(
        (Join-Path $env:ProgramFiles 'Docker\Docker'),
        (Join-Path $env:LOCALAPPDATA 'Programs\DockerDesktop'),
        (Join-Path $env:LOCALAPPDATA 'Docker'))
    foreach ($dockerHome in $dockerHomes) {
        $bin = Join-Path $dockerHome 'resources\bin'
        if ((Test-Path $bin) -and ($env:Path -notlike "*$bin*")) { $env:Path = "$bin;$env:Path" }
    }
    $docker = Invoke-Logged docker @('info', '--format', '{{.ServerVersion}}') -Quiet
    if ($docker.Code -ne 0) {
        $desktop = $dockerHomes | ForEach-Object { Join-Path $_ 'Docker Desktop.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
        if (-not $desktop) { throw 'Docker is not running and Docker Desktop was not found.' }
        Write-Step 'Starting Docker Desktop (this can take a minute or two)'
        Start-Process $desktop
        $deadline = (Get-Date).AddMinutes(4)
        do {
            Start-Sleep -Seconds 5
            $docker = Invoke-Logged docker @('info', '--format', '{{.ServerVersion}}') -Quiet
        } while ($docker.Code -ne 0 -and (Get-Date) -lt $deadline)
        if ($docker.Code -ne 0) { throw 'Docker engine did not start within 4 minutes.' }
    }
    Write-Result 'Docker engine' $true ("version " + $docker.Output.Trim())

    # 2. .env file with local container passwords
    $envFile = Join-Path $root '.env'
    if (-not (Test-Path $envFile)) {
        Write-Step 'No .env found: creating one with new random local passwords'
        Set-Content -Path $envFile -Value @(
            "MSSQL_SA_PASSWORD=$(New-StrongPassword)",
            'RABBITMQ_USER=marketlane',
            "RABBITMQ_PASSWORD=$(New-StrongPassword)")
    }
    $dotenv = @{}
    foreach ($line in Get-Content $envFile) {
        if ($line -match '^\s*([^#=\s]+)\s*=\s*(.*)$') { $dotenv[$Matches[1]] = $Matches[2].Trim().Trim('"') }
    }
    $sqlPassword = $dotenv['MSSQL_SA_PASSWORD']
    $rabbitUser = $dotenv['RABBITMQ_USER']; if (-not $rabbitUser) { $rabbitUser = 'marketlane' }
    $rabbitPassword = $dotenv['RABBITMQ_PASSWORD']
    if (-not $sqlPassword -or -not $rabbitPassword) { throw '.env must define MSSQL_SA_PASSWORD and RABBITMQ_PASSWORD.' }

    # 3. Containers (pick free host ports if the defaults are taken by other programs)
    $sqlPort = Select-HostPort 'MSSQL_PORT' 1433 'marketlane-sql' 1433 $dotenv $envFile
    $rabbitPort = Select-HostPort 'RABBITMQ_PORT' 5672 'marketlane-rabbitmq' 5672 $dotenv $envFile
    $null = Select-HostPort 'RABBITMQ_MANAGEMENT_PORT' 15672 'marketlane-rabbitmq' 15672 $dotenv $envFile
    $ollamaPort = Select-HostPort 'OLLAMA_PORT' 11434 'marketlane-ollama' 11434 $dotenv $envFile
    Write-Step "Starting SQL Server (port $sqlPort) and RabbitMQ (port $rabbitPort) containers"
    $compose = Invoke-Logged docker @('compose', 'up', '-d')
    if ($compose.Code -ne 0) { throw 'docker compose up failed (see log).' }

    Write-Step 'Waiting for SQL Server to accept logins'
    $sqlReady = $false; $loginFailed = $false
    $deadline = (Get-Date).AddMinutes(3)
    while ((Get-Date) -lt $deadline -and -not $sqlReady) {
        $state = (Invoke-Logged docker @('inspect', '-f', '{{.State.Status}}', 'marketlane-sql') -Quiet).Output.Trim()
        if ($state -eq 'exited') { break }
        foreach ($tool in @('/opt/mssql-tools18/bin/sqlcmd', '/opt/mssql-tools/bin/sqlcmd')) {
            $probe = Invoke-Logged docker @('exec', 'marketlane-sql', $tool, '-S', 'localhost', '-U', 'sa', '-P', $sqlPassword, '-C', '-b', '-Q', 'SELECT 1') -Quiet
            if ($probe.Code -eq 0) { $sqlReady = $true; break }
            if ($probe.Output -match 'Login failed') { $loginFailed = $true }
        }
        if (-not $sqlReady) { Start-Sleep -Seconds 5 }
    }
    if (-not $sqlReady) {
        Add-Content -Path $log -Value (Invoke-Logged docker @('logs', '--tail', '40', 'marketlane-sql') -Quiet).Output
        if ($loginFailed) { throw 'SQL Server is running but rejects the sa password from .env (the database volume was probably created with a different password).' }
        throw 'SQL Server did not become ready (container log tail written to the setup log).'
    }
    Write-Result 'SQL Server container' $true "accepting logins on localhost,$sqlPort"

    Write-Step 'Waiting for RabbitMQ'
    $rabbitReady = $false
    $deadline = (Get-Date).AddMinutes(2)
    while ((Get-Date) -lt $deadline -and -not $rabbitReady) {
        $ping = Invoke-Logged docker @('exec', 'marketlane-rabbitmq', 'rabbitmq-diagnostics', '-q', 'ping') -Quiet
        if ($ping.Code -eq 0) { $rabbitReady = $true } else { Start-Sleep -Seconds 5 }
    }
    Write-Result 'RabbitMQ container' $rabbitReady $(if ($rabbitReady) { 'ping ok' } else { 'not ready; API will use the logging publisher' })

    # Local AI model (Ollama). The first run downloads about 2 GB.
    $aiModel = 'llama3.2:3b'
    Write-Step 'Waiting for Ollama'
    $ollamaReady = $false
    $deadline = (Get-Date).AddMinutes(2)
    while ((Get-Date) -lt $deadline -and -not $ollamaReady) {
        $models = Invoke-Logged docker @('exec', 'marketlane-ollama', 'ollama', 'list') -Quiet
        if ($models.Code -eq 0) { $ollamaReady = $true } else { Start-Sleep -Seconds 3 }
    }
    if ($ollamaReady -and $models.Output -notmatch [regex]::Escape($aiModel)) {
        Write-Step "Downloading AI model $aiModel (about 2 GB, first time only)"
        $pull = Invoke-Logged docker @('exec', 'marketlane-ollama', 'ollama', 'pull', $aiModel) -Quiet
        if ($pull.Code -ne 0) { $ollamaReady = $false; Add-Content -Path $log -Value $pull.Output }
    }
    # Embedding model for the RAG shopping assistant (about 270 MB, first time only).
    $embeddingModel = 'nomic-embed-text'
    if ($ollamaReady -and $models.Output -notmatch [regex]::Escape($embeddingModel)) {
        Write-Step "Downloading embedding model $embeddingModel (about 270 MB, first time only)"
        $pullEmbed = Invoke-Logged docker @('exec', 'marketlane-ollama', 'ollama', 'pull', $embeddingModel) -Quiet
        if ($pullEmbed.Code -ne 0) { $ollamaReady = $false; Add-Content -Path $log -Value $pullEmbed.Output }
    }
    Write-Result 'Ollama with local AI model' $ollamaReady $(if ($ollamaReady) { "$aiModel + $embeddingModel on localhost:$ollamaPort" } else { 'not ready (see log); AI features will return 503' })

    $connectionString = "Server=127.0.0.1,$sqlPort;Database=MarketplaceDb;User Id=sa;Password=$sqlPassword;Encrypt=True;TrustServerCertificate=True"
    $env:ConnectionStrings__MarketplaceDb = $connectionString
    $hostListeners = (Get-NetTCPConnection -LocalPort $sqlPort -State Listen -ErrorAction SilentlyContinue |
        ForEach-Object { "{0}:{1} {2}" -f $_.LocalAddress, $_.LocalPort, (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName }) -join '; '
    Add-Content -Path $log -Value "Listeners on port ${sqlPort}: $hostListeners"
    Write-Result 'Windows can reach SQL port' (Test-TcpConnect $sqlPort) "127.0.0.1:$sqlPort (listeners: $hostListeners)"

    # 4. Stop any API instance that would lock the build output
    Get-Process -Name 'Marketplace.Api' -ErrorAction SilentlyContinue | ForEach-Object {
        Write-Step "Stopping running Marketplace.Api (PID $($_.Id)) so the build can replace its files"
        Stop-Process -Id $_.Id -Force
    }

    # 5. Vulnerable package fix
    Write-Step 'Updating Microsoft.Bcl.Cryptography to the latest version'
    $add = Invoke-Logged dotnet @('add', 'src/Marketplace.Infrastructure/Marketplace.Infrastructure.csproj', 'package', 'Microsoft.Bcl.Cryptography')
    $vuln = Invoke-Logged dotnet @('list', 'Marketplace.sln', 'package', '--vulnerable', '--include-transitive')
    $vulnClean = ($add.Code -eq 0) -and ($vuln.Code -eq 0) -and ($vuln.Output -notmatch '\b(Low|Moderate|High|Critical)\b')
    Write-Result 'No vulnerable NuGet packages' $vulnClean $(if ($vulnClean) { 'dotnet list --vulnerable is clean' } else { 'see log for remaining packages' })

    # 6. User secrets (so plain "dotnet run" works without $env variables)
    Write-Step 'Storing local settings in .NET User Secrets'
    Invoke-Logged dotnet @('user-secrets', 'init', '--project', $apiProject) -Quiet | Out-Null
    $existing = @{}
    foreach ($line in ((Invoke-Logged dotnet @('user-secrets', 'list', '--project', $apiProject) -Quiet).Output -split "`r?`n")) {
        if ($line -match '^(.+?) = (.*)$') { $existing[$Matches[1]] = $Matches[2] }
    }
    $secrets = [ordered]@{ 'ConnectionStrings:MarketplaceDb' = $connectionString }
    if ($rabbitReady) {
        $secrets['RabbitMq:UserName'] = $rabbitUser
        $secrets['RabbitMq:Password'] = $rabbitPassword
        $secrets['RabbitMq:Port'] = "$rabbitPort"
    }
    $secrets['Ai:Ollama:Endpoint'] = "http://localhost:$ollamaPort"
    $secrets['Ai:Ollama:Model'] = $aiModel
    $adminEmail = $existing['DevSeed:AdminEmail']
    if (-not $adminEmail) { $adminEmail = 'admin@marketlane.local'; $secrets['DevSeed:AdminEmail'] = $adminEmail }
    $adminPassword = $existing['DevSeed:AdminPassword']
    if (-not $adminPassword) { $adminPassword = New-StrongPassword; $secrets['DevSeed:AdminPassword'] = $adminPassword }
    foreach ($key in $secrets.Keys) {
        $set = Invoke-Logged dotnet @('user-secrets', 'set', $key, $secrets[$key], '--project', $apiProject) -Quiet
        if ($set.Code -ne 0) { throw "Could not store user secret $key." }
    }
    Write-Result 'User secrets' $true ("stored: " + (($secrets.Keys) -join ', '))

    # 6b. NuGet packages: add once (latest stable) before anything compiles; include test projects in the solution
    $testProjects = [ordered]@{
        'src/Marketplace.Application/Marketplace.Application.csproj' = @('Microsoft.Extensions.AI')
        'src/Marketplace.Api/Marketplace.Api.csproj' = @('OllamaSharp')
        'evals/Marketplace.Evals/Marketplace.Evals.csproj' = @('OllamaSharp')
        'tests/Marketplace.UnitTests/Marketplace.UnitTests.csproj' = @('Microsoft.NET.Test.Sdk', 'xunit.v3', 'xunit.runner.visualstudio')
        'tests/Marketplace.Api.IntegrationTests/Marketplace.Api.IntegrationTests.csproj' = @('Microsoft.NET.Test.Sdk', 'xunit.v3', 'xunit.runner.visualstudio', 'Microsoft.AspNetCore.Mvc.Testing')
    }
    $solutionProjects = (Invoke-Logged dotnet @('sln', 'Marketplace.sln', 'list') -Quiet).Output
    foreach ($project in $testProjects.Keys) {
        if (-not (Test-Path $project)) { continue }
        $projectXml = Get-Content $project -Raw
        foreach ($package in $testProjects[$project]) {
            if ($projectXml -notmatch ('Include="' + [regex]::Escape($package) + '"')) {
                Write-Step "Adding $package to $(Split-Path $project -Leaf)"
                $addPackage = Invoke-Logged dotnet @('add', $project, 'package', $package)
                if ($addPackage.Code -ne 0) { throw "Could not add $package to $project." }
            }
        }
        if ($solutionProjects -notmatch [regex]::Escape((Split-Path $project -Leaf))) {
            Write-Step "Adding $(Split-Path $project -Leaf) to the solution"
            Invoke-Logged dotnet @('sln', 'Marketplace.sln', 'add', $project) | Out-Null
        }
    }

    # 7. Database schema
    Write-Step 'Applying EF Core migrations'
    Invoke-Logged dotnet @('tool', 'restore') | Out-Null
    $efProject = @('--project', 'src/Marketplace.Infrastructure', '--startup-project', $apiProject)
    # A new migration is requested by writing its name to .local-setup\pending-migration-name.txt.
    $pendingNameFile = Join-Path $logDir 'pending-migration-name.txt'
    if (Test-Path $pendingNameFile) {
        $migrationName = (Get-Content $pendingNameFile -Raw).Trim()
        Remove-Item $pendingNameFile
        Write-Step "Creating EF Core migration $migrationName"
        $addMigration = Invoke-Logged dotnet (@('ef', 'migrations', 'add', $migrationName, '--output-dir', 'Persistence/Migrations') + $efProject)
        Write-Result "Create migration $migrationName" ($addMigration.Code -eq 0) $(if ($addMigration.Code -eq 0) { 'created' } else { 'failed (see log)' })
        if ($addMigration.Code -ne 0) {
            # Keep the request for the next run, and log the compiler errors (ef only says "Build failed").
            Set-Content -Path $pendingNameFile -Value $migrationName
            $build = Invoke-Logged dotnet @('build', $apiProject, '-nologo', '-v', 'q', '-clp:ErrorsOnly') -Quiet
            Add-Content -Path $log -Value $build.Output
            throw "Could not create migration $migrationName."
        }
    }
    $migrate = Invoke-Logged dotnet @('ef', 'database', 'update', '--project', 'src/Marketplace.Infrastructure', '--startup-project', $apiProject)
    if ($migrate.Code -ne 0) { throw 'dotnet ef database update failed (see log).' }
    Write-Result 'Database migrations' $true 'MarketplaceDb is up to date'
    $pendingModel = Invoke-Logged dotnet (@('ef', 'migrations', 'has-pending-model-changes') + $efProject)
    Write-Result 'Model matches migrations' ($pendingModel.Code -eq 0) $(if ($pendingModel.Code -eq 0) { 'no pending model changes' } else { 'model changed without a migration (see log)' })

    # 9. Build
    Write-Step 'Building the .NET solution'
    $build = Invoke-Logged dotnet @('build', 'Marketplace.sln', '-nologo')
    Write-Result '.NET build' ($build.Code -eq 0) $(if ($build.Code -eq 0) { 'succeeded' } else { 'failed (see log)' })
    if ($build.Code -ne 0) { throw '.NET build failed.' }

    Write-Step 'Running unit and integration tests (separate MarketplaceDb_Tests database)'
    $env:MARKETPLACE_TEST_DB = "Server=127.0.0.1,$sqlPort;Database=MarketplaceDb_Tests;User Id=sa;Password=$sqlPassword;Encrypt=True;TrustServerCertificate=True"
    $tests = Invoke-Logged dotnet @('test', '--solution', 'Marketplace.sln', '--no-build')
    $testSummary = (($tests.Output -split "`r?`n") | Where-Object { $_ -match '^\s*(total|failed|succeeded|skipped):' } | ForEach-Object { $_.Trim() }) -join ', '
    if (-not $testSummary) { $testSummary = 'no summary found (see log)' }
    Write-Result 'dotnet test' ($tests.Code -eq 0) $testSummary

    Write-Step 'Building the Angular app'
    Push-Location (Join-Path $root 'marketplace-web')
    if (-not (Test-Path 'node_modules')) { Invoke-Logged npm @('ci') | Out-Null }
    $ng = Invoke-Logged npm @('run', 'build')
    Pop-Location
    Write-Result 'Angular build' ($ng.Code -eq 0) $(if ($ng.Code -eq 0) { 'succeeded' } else { 'failed (see log)' })

    # 9. Start the API and run smoke tests
    Write-Step 'Starting the API on http://localhost:5001'
    $exe = Join-Path $root 'src\Marketplace.Api\bin\Debug\net11.0\Marketplace.Api.exe'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = 'http://localhost:5001'
    $apiProcess = Start-Process -FilePath $exe -WorkingDirectory (Join-Path $root 'src\Marketplace.Api') `
        -RedirectStandardOutput (Join-Path $logDir 'api-out.txt') -RedirectStandardError (Join-Path $logDir 'api-err.txt') `
        -WindowStyle Hidden -PassThru
    $base = 'http://localhost:5001'
    $products = @{ Code = -1 }
    $deadline = (Get-Date).AddSeconds(90)
    while ((Get-Date) -lt $deadline -and $products.Code -ne 200) {
        Start-Sleep -Seconds 3
        $products = Get-Status 'GET' "$base/api/products" @{} $null
    }
    $productCount = 0
    if ($products.Code -eq 200) { $productCount = ($products.Content | ConvertFrom-Json).totalCount }
    Write-Result 'GET /api/products' ($products.Code -eq 200) "HTTP $($products.Code), $productCount products"
    if ($products.Code -ne 200) { throw 'API did not start (see .local-setup\api-out.txt).' }

    $seedLog = Get-Content (Join-Path $logDir 'api-out.txt') -Raw
    $seeded = $seedLog -match 'development admin'
    Write-Result 'Development admin seed ran' $seeded $(if ($seedLog -match 'Created development admin') { 'admin created' } elseif ($seeded) { 'admin already existed' } else { 'no seed log line' })

    $adminLogin = Get-Status 'POST' "$base/api/auth/login" @{} (@{ email = $adminEmail; password = $adminPassword } | ConvertTo-Json)
    $adminToken = $null; $adminRole = ''
    if ($adminLogin.Code -eq 200) { $json = $adminLogin.Content | ConvertFrom-Json; $adminToken = $json.accessToken; $adminRole = $json.role }
    Write-Result 'Admin login' (($adminLogin.Code -eq 200) -and ($adminRole -eq 'Admin')) "HTTP $($adminLogin.Code), role '$adminRole'"

    if ($adminToken) {
        $adminUsers = Get-Status 'GET' "$base/api/admin/users" @{ Authorization = "Bearer $adminToken" } $null
        Write-Result 'Admin -> GET /api/admin/users' ($adminUsers.Code -eq 200) "HTTP $($adminUsers.Code) (expected 200)"
        $me = Get-Status 'GET' "$base/api/auth/me" @{ Authorization = "Bearer $adminToken" } $null
        Write-Result 'Admin -> GET /api/auth/me' ($me.Code -eq 200) "HTTP $($me.Code) (expected 200)"
    }

    $customerEmail = "smoketest-$([guid]::NewGuid().ToString('N').Substring(0, 8))@marketlane.local"
    $customerPassword = New-StrongPassword
    $register = Get-Status 'POST' "$base/api/auth/register" @{} (@{ email = $customerEmail; password = $customerPassword } | ConvertTo-Json)
    $customerToken = $null; $customerRole = ''
    if ($register.Code -eq 201) { $json = $register.Content | ConvertFrom-Json; $customerToken = $json.accessToken; $customerRole = $json.role }
    Write-Result 'Customer registration' (($register.Code -eq 201) -and ($customerRole -eq 'Customer')) "HTTP $($register.Code), role '$customerRole' (test user $customerEmail)"

    if ($customerToken) {
        $forbidden = Get-Status 'GET' "$base/api/admin/users" @{ Authorization = "Bearer $customerToken" } $null
        Write-Result 'Customer -> GET /api/admin/users' ($forbidden.Code -eq 403) "HTTP $($forbidden.Code) (expected 403)"
    }

    $anonymous = Get-Status 'GET' "$base/api/admin/users" @{} $null
    Write-Result 'No token -> GET /api/admin/users' ($anonymous.Code -eq 401) "HTTP $($anonymous.Code) (expected 401)"

    # Seller onboarding (Step 2)
    if ($customerToken -and $adminToken) {
        $customerAuth = @{ Authorization = "Bearer $customerToken" }
        $adminAuth = @{ Authorization = "Bearer $adminToken" }
        $suffix = [guid]::NewGuid().ToString('N').Substring(0, 6)
        $shopName = "Smoke Test Shop $suffix"

        $mine = Get-Status 'GET' "$base/api/sellers/applications/me" $customerAuth $null
        Write-Result 'Seller: no application yet' ($mine.Code -eq 404) "HTTP $($mine.Code) (expected 404)"

        $tooShort = Get-Status 'POST' "$base/api/sellers/applications" $customerAuth (@{ shopName = 'ab'; description = '' } | ConvertTo-Json)
        Write-Result 'Seller: too-short shop name rejected' ($tooShort.Code -eq 400) "HTTP $($tooShort.Code) (expected 400)"

        $apply = Get-Status 'POST' "$base/api/sellers/applications" $customerAuth (@{ shopName = $shopName; description = 'Created by the setup smoke test.' } | ConvertTo-Json)
        $applicationId = $null; $applyStatus = ''
        if ($apply.Code -eq 201) { $json = $apply.Content | ConvertFrom-Json; $applicationId = $json.id; $applyStatus = $json.status }
        Write-Result 'Seller: customer applies' (($apply.Code -eq 201) -and ($applyStatus -eq 'Pending')) "HTTP $($apply.Code), status '$applyStatus'"

        $again = Get-Status 'POST' "$base/api/sellers/applications" $customerAuth (@{ shopName = "$shopName 2"; description = '' } | ConvertTo-Json)
        Write-Result 'Seller: second application blocked' ($again.Code -eq 409) "HTTP $($again.Code) (expected 409)"

        $customerList = Get-Status 'GET' "$base/api/admin/seller-applications" $customerAuth $null
        Write-Result 'Seller: customer cannot list applications' ($customerList.Code -eq 403) "HTTP $($customerList.Code) (expected 403)"

        $pending = Get-Status 'GET' "$base/api/admin/seller-applications?status=Pending" $adminAuth $null
        $listed = ($pending.Code -eq 200) -and ($pending.Content -match [regex]::Escape("$applicationId"))
        Write-Result 'Seller: admin sees pending application' $listed "HTTP $($pending.Code)"

        if ($applicationId) {
            $customerApprove = Get-Status 'POST' "$base/api/admin/seller-applications/$applicationId/approve" $customerAuth '{}'
            Write-Result 'Seller: customer cannot approve' ($customerApprove.Code -eq 403) "HTTP $($customerApprove.Code) (expected 403)"

            $approve = Get-Status 'POST' "$base/api/admin/seller-applications/$applicationId/approve" $adminAuth '{}'
            $approvedStatus = ''; if ($approve.Code -eq 200) { $approvedStatus = ($approve.Content | ConvertFrom-Json).status }
            Write-Result 'Seller: admin approves' (($approve.Code -eq 200) -and ($approvedStatus -eq 'Approved')) "HTTP $($approve.Code), status '$approvedStatus'"

            $approveTwice = Get-Status 'POST' "$base/api/admin/seller-applications/$applicationId/approve" $adminAuth '{}'
            Write-Result 'Seller: cannot approve twice' ($approveTwice.Code -eq 409) "HTTP $($approveTwice.Code) (expected 409)"

            $relogin = Get-Status 'POST' "$base/api/auth/login" @{} (@{ email = $customerEmail; password = $customerPassword } | ConvertTo-Json)
            $newRole = ''; if ($relogin.Code -eq 200) { $newRole = ($relogin.Content | ConvertFrom-Json).role }
            Write-Result 'Seller: role is Seller after signing in again' ($newRole -eq 'Seller') "role '$newRole'"
        }

        # Reject and resubmit flow with a second customer
        $secondEmail = "smoketest-$([guid]::NewGuid().ToString('N').Substring(0, 8))@marketlane.local"
        $secondPassword = New-StrongPassword
        $secondSellerAuth = $null
        $second = Get-Status 'POST' "$base/api/auth/register" @{} (@{ email = $secondEmail; password = $secondPassword } | ConvertTo-Json)
        if ($second.Code -eq 201) {
            $secondAuth = @{ Authorization = "Bearer $(($second.Content | ConvertFrom-Json).accessToken)" }
            $duplicate = Get-Status 'POST' "$base/api/sellers/applications" $secondAuth (@{ shopName = $shopName.ToUpperInvariant(); description = '' } | ConvertTo-Json)
            Write-Result 'Seller: duplicate shop name blocked (any case)' ($duplicate.Code -eq 409) "HTTP $($duplicate.Code) (expected 409)"

            $secondApply = Get-Status 'POST' "$base/api/sellers/applications" $secondAuth (@{ shopName = "Second Smoke Shop $suffix"; description = '' } | ConvertTo-Json)
            $secondId = $null; if ($secondApply.Code -eq 201) { $secondId = ($secondApply.Content | ConvertFrom-Json).id }
            if ($secondId) {
                $noReason = Get-Status 'POST' "$base/api/admin/seller-applications/$secondId/reject" $adminAuth (@{ reason = '' } | ConvertTo-Json)
                Write-Result 'Seller: reject needs a reason' ($noReason.Code -eq 400) "HTTP $($noReason.Code) (expected 400)"

                $reject = Get-Status 'POST' "$base/api/admin/seller-applications/$secondId/reject" $adminAuth (@{ reason = 'Please describe what you sell.' } | ConvertTo-Json)
                $rejectedStatus = ''; if ($reject.Code -eq 200) { $rejectedStatus = ($reject.Content | ConvertFrom-Json).status }
                Write-Result 'Seller: admin rejects with reason' ($rejectedStatus -eq 'Rejected') "HTTP $($reject.Code), status '$rejectedStatus'"

                $resubmit = Get-Status 'POST' "$base/api/sellers/applications" $secondAuth (@{ shopName = "Second Smoke Shop $suffix"; description = 'Handmade ceramics.' } | ConvertTo-Json)
                $resubmitStatus = ''; if ($resubmit.Code -eq 201) { $resubmitStatus = ($resubmit.Content | ConvertFrom-Json).status }
                Write-Result 'Seller: rejected applicant can resubmit' ($resubmitStatus -eq 'Pending') "HTTP $($resubmit.Code), status '$resubmitStatus'"

                # Approve the second shop too, so we have two sellers for ownership tests.
                $null = Get-Status 'POST' "$base/api/admin/seller-applications/$secondId/approve" $adminAuth '{}'
                $secondLogin = Get-Status 'POST' "$base/api/auth/login" @{} (@{ email = $secondEmail; password = $secondPassword } | ConvertTo-Json)
                if ($secondLogin.Code -eq 200) { $secondSellerAuth = @{ Authorization = "Bearer $(($secondLogin.Content | ConvertFrom-Json).accessToken)" } }
            }
        }

        # Seller product management and ownership (Step 3)
        if ($relogin -and $relogin.Code -eq 200) {
            $sellerAuth = @{ Authorization = "Bearer $(($relogin.Content | ConvertFrom-Json).accessToken)" }
            $productsUrl = "$base/api/seller/products"

            $empty = Get-Status 'GET' $productsUrl $sellerAuth $null
            Write-Result 'Products: new seller starts with none' (($empty.Code -eq 200) -and ($empty.Content.Trim() -eq '[]')) "HTTP $($empty.Code)"

            $asCustomer = Get-Status 'GET' $productsUrl $customerAuth $null
            Write-Result 'Products: customer token cannot use seller API' ($asCustomer.Code -eq 403) "HTTP $($asCustomer.Code) (expected 403)"

            $zeroPrice = Get-Status 'POST' $productsUrl $sellerAuth (@{ categoryId = 'c0000000-0000-0000-0000-000000000002'; name = 'Bad price'; description = ''; price = 0; stockQuantity = 1 } | ConvertTo-Json)
            Write-Result 'Products: price 0 rejected' ($zeroPrice.Code -eq 400) "HTTP $($zeroPrice.Code) (expected 400)"

            $threeDecimals = Get-Status 'POST' $productsUrl $sellerAuth '{"categoryId":"c0000000-0000-0000-0000-000000000002","name":"Bad decimals","description":"","price":1.999,"stockQuantity":1}'
            Write-Result 'Products: 3 decimal places rejected' ($threeDecimals.Code -eq 400) "HTTP $($threeDecimals.Code) (expected 400)"

            $productName = "Smoke Product $suffix"
            $create = Get-Status 'POST' $productsUrl $sellerAuth "{`"categoryId`":`"c0000000-0000-0000-0000-000000000002`",`"name`":`"$productName`",`"description`":`"Made by the smoke test.`",`"price`":12.50,`"stockQuantity`":5}"
            $productId = $null; if ($create.Code -eq 201) { $productId = ($create.Content | ConvertFrom-Json).id }
            Write-Result 'Products: seller creates a product' ($create.Code -eq 201) "HTTP $($create.Code)"

            $catalog = Get-Status 'GET' "$base/api/products?search=$([uri]::EscapeDataString($productName))" @{} $null
            $inCatalog = $catalog.Content -match [regex]::Escape($productName) -and $catalog.Content -match [regex]::Escape($shopName)
            Write-Result 'Products: visible in public catalog with shop name' $inCatalog "HTTP $($catalog.Code)"

            if ($productId) {
                $update = Get-Status 'PUT' "$productsUrl/$productId" $sellerAuth "{`"categoryId`":`"c0000000-0000-0000-0000-000000000002`",`"name`":`"$productName`",`"description`":`"Updated.`",`"price`":15.75,`"stockQuantity`":3}"
                $updatedPrice = $null; if ($update.Code -eq 200) { $updatedPrice = ($update.Content | ConvertFrom-Json).price }
                Write-Result 'Products: seller updates own product' (($update.Code -eq 200) -and ($updatedPrice -eq 15.75)) "HTTP $($update.Code), price $updatedPrice"

                if ($secondSellerAuth) {
                    $otherGet = Get-Status 'GET' "$productsUrl/$productId" $secondSellerAuth $null
                    Write-Result "Ownership: other seller cannot read it" ($otherGet.Code -eq 404) "HTTP $($otherGet.Code) (expected 404)"
                    $otherPut = Get-Status 'PUT' "$productsUrl/$productId" $secondSellerAuth "{`"categoryId`":`"c0000000-0000-0000-0000-000000000002`",`"name`":`"Hijacked`",`"description`":`"`",`"price`":1,`"stockQuantity`":0}"
                    Write-Result "Ownership: other seller cannot edit it" ($otherPut.Code -eq 404) "HTTP $($otherPut.Code) (expected 404)"
                    $otherHide = Get-Status 'POST' "$productsUrl/$productId/deactivate" $secondSellerAuth '{}'
                    Write-Result "Ownership: other seller cannot hide it" ($otherHide.Code -eq 404) "HTTP $($otherHide.Code) (expected 404)"
                    $otherList = Get-Status 'GET' $productsUrl $secondSellerAuth $null
                    Write-Result "Ownership: not in other seller's list" (($otherList.Code -eq 200) -and ($otherList.Content -notmatch [regex]::Escape($productName))) "HTTP $($otherList.Code)"
                } else {
                    Write-Result 'Ownership: second seller available' $false 'could not create a second seller for the test'
                }

                $demoEdit = Get-Status 'PUT' "$productsUrl/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1" $sellerAuth "{`"categoryId`":`"c0000000-0000-0000-0000-000000000002`",`"name`":`"Hijacked`",`"description`":`"`",`"price`":1,`"stockQuantity`":0}"
                Write-Result "Ownership: cannot edit a demo shop's product" ($demoEdit.Code -eq 404) "HTTP $($demoEdit.Code) (expected 404)"

                $hide = Get-Status 'POST' "$productsUrl/$productId/deactivate" $sellerAuth '{}'
                $catalogAfterHide = Get-Status 'GET' "$base/api/products?search=$([uri]::EscapeDataString($productName))" @{} $null
                Write-Result 'Products: hidden product leaves the catalog' (($hide.Code -eq 200) -and ($catalogAfterHide.Content -notmatch [regex]::Escape($productName))) "HTTP $($hide.Code)"

                $show = Get-Status 'POST' "$productsUrl/$productId/activate" $sellerAuth '{}'
                $isActive = $false; if ($show.Code -eq 200) { $isActive = ($show.Content | ConvertFrom-Json).isActive }
                Write-Result 'Products: seller can show it again' (($show.Code -eq 200) -and $isActive) "HTTP $($show.Code)"

                # AI description writer against the REAL local model (slow on CPU: up to ~2 minutes the first time).
                $aiBody = '{"productName":"Stoneware mug","categoryId":"c0000000-0000-0000-0000-000000000002","notes":"hand-thrown, 350 ml, speckled glaze, dishwasher safe","tone":"warm"}'
                $aiWatch = [System.Diagnostics.Stopwatch]::StartNew()
                $aiResponse = Get-Status 'POST' "$base/api/seller/ai/product-description" $sellerAuth $aiBody
                $aiWatch.Stop()
                if ($ollamaReady) {
                    $aiText = ''; if ($aiResponse.Code -eq 200) { $aiText = ($aiResponse.Content | ConvertFrom-Json).description }
                    Write-Result 'AI: description from the local model' (($aiResponse.Code -eq 200) -and ($aiText.Length -ge 40)) "HTTP $($aiResponse.Code) in $([int]$aiWatch.Elapsed.TotalSeconds) s, $($aiText.Length) characters"
                    if ($aiText) { Add-Content -Path $log -Value "AI sample description: $aiText" }
                } else {
                    Write-Result 'AI: friendly 503 when the model is down' ($aiResponse.Code -eq 503) "HTTP $($aiResponse.Code)"
                }

                # Natural-language search against the REAL local model.
                $askWatch = [System.Diagnostics.Stopwatch]::StartNew()
                $ask = Get-Status 'POST' "$base/api/products/ai-search" @{} '{"query":"cheapest coffee under 20"}'
                $askWatch.Stop()
                if ($ask.Code -eq 200) {
                    $askJson = $ask.Content | ConvertFrom-Json
                    $understood = $askJson.interpretation | ConvertTo-Json -Compress
                    Add-Content -Path $log -Value "AI search interpretation: $understood"
                    $expectAi = [bool]$ollamaReady
                    $askOk = ($askJson.aiUsed -eq $expectAi) -and ($askJson.interpretation.maxPrice -eq 20) -and ($null -eq $askJson.interpretation.minPrice) -and ($askJson.results.totalCount -ge 1)
                    Write-Result 'AI: natural-language search' $askOk "HTTP 200 in $([int]$askWatch.Elapsed.TotalSeconds) s, aiUsed=$($askJson.aiUsed), $($askJson.results.totalCount) result(s), understood $understood"
                } else {
                    Write-Result 'AI: natural-language search' $false "HTTP $($ask.Code)"
                }

                # Seller operations agent (FDE step 5): tool calling against the REAL local model.
                if ($ollamaReady) {
                    $agentWatch = [System.Diagnostics.Stopwatch]::StartNew()
                    $agentBody = @{ message = 'Which of my products have 10 or fewer items in stock?' } | ConvertTo-Json -Compress
                    $agent = Get-Status 'POST' "$base/api/seller/agent" $sellerAuth $agentBody
                    $agentWatch.Stop()
                    $agentJson = $null; if ($agent.Code -eq 200) { $agentJson = $agent.Content | ConvertFrom-Json }
                    $agentTools = @($agentJson.steps | ForEach-Object { $_.tool })
                    if ($agentJson) { Add-Content -Path $log -Value "Agent Q: low stock | tools: $($agentTools -join ', ') | A: $($agentJson.message)" }
                    Write-Result 'Agent: answers from its tools' (($agent.Code -eq 200) -and ($agentTools -contains 'list_my_products')) "HTTP $($agent.Code) in $([int]$agentWatch.Elapsed.TotalSeconds) s, tools: $($agentTools -join ', ')"

                    $proposeBody = @{ message = "Set the stock of $productName to 7." } | ConvertTo-Json -Compress
                    $propose = Get-Status 'POST' "$base/api/seller/agent" $sellerAuth $proposeBody
                    $proposal = $null
                    if ($propose.Code -eq 200) {
                        $proposeJson = $propose.Content | ConvertFrom-Json
                        $proposal = @($proposeJson.proposals | Where-Object { $_.kind -eq 'set_stock' -and $_.productId -eq $productId }) | Select-Object -First 1
                        Add-Content -Path $log -Value "Agent Q: set stock | tools: $((@($proposeJson.steps | ForEach-Object { $_.tool })) -join ', ') | A: $($proposeJson.message)"
                    }
                    $stockBefore = $null; $check = Get-Status 'GET' "$productsUrl/$productId" $sellerAuth $null
                    if ($check.Code -eq 200) { $stockBefore = ($check.Content | ConvertFrom-Json).stockQuantity }
                    $proposedOk = ($proposal -ne $null) -and ($proposal.after -eq '7') -and ("$stockBefore" -eq $proposal.before)
                    Write-Result 'Agent: proposes a change without applying it' $proposedOk "HTTP $($propose.Code), proposal $($proposal.before) -> $($proposal.after), stock still $stockBefore"
                    if ($proposal) {
                        $applyBody = @{ kind = $proposal.kind; productId = $proposal.productId; before = $proposal.before; after = $proposal.after } | ConvertTo-Json -Compress
                        $apply = Get-Status 'POST' "$base/api/seller/agent/apply" $sellerAuth $applyBody
                        $again = Get-Status 'POST' "$base/api/seller/agent/apply" $sellerAuth $applyBody
                        $applied = $null; if ($apply.Code -eq 200) { $applied = ($apply.Content | ConvertFrom-Json).stockQuantity }
                        Write-Result 'Agent: seller approval applies it once' (($apply.Code -eq 200) -and ($applied -eq 7) -and ($again.Code -eq 409)) "HTTP $($apply.Code), stock now $applied; applying again: HTTP $($again.Code) (expected 409)"
                    }
                }

                $noCategory = Get-Status 'POST' $productsUrl $sellerAuth '{"name":"No category","description":"","price":5,"stockQuantity":1}'
                Write-Result 'Products: category is required' ($noCategory.Code -eq 400) "HTTP $($noCategory.Code) (expected 400)"
                $badCategory = Get-Status 'POST' $productsUrl $sellerAuth '{"categoryId":"99999999-9999-9999-9999-999999999999","name":"Bad category","description":"","price":5,"stockQuantity":1}'
                Write-Result 'Products: unknown category rejected' ($badCategory.Code -eq 400) "HTTP $($badCategory.Code) (expected 400)"
            }
        }
    }

    # RAG shopping assistant (FDE step 4): build the index, then ask real questions against the real models.
    if ($adminToken) {
        $anonReindex = Get-Status 'POST' "$base/api/admin/knowledge/reindex" @{} '{}'
        Write-Result 'Assistant: reindex needs an admin' ($anonReindex.Code -eq 401) "HTTP $($anonReindex.Code) (expected 401)"
        $indexWatch = [System.Diagnostics.Stopwatch]::StartNew()
        $reindex = Get-Status 'POST' "$base/api/admin/knowledge/reindex" @{ Authorization = "Bearer $adminToken" } '{}'
        $indexWatch.Stop()
        if ($ollamaReady) {
            $indexReport = $null; if ($reindex.Code -eq 200) { $indexReport = $reindex.Content | ConvertFrom-Json }
            Write-Result 'Assistant: knowledge index built' (($reindex.Code -eq 200) -and ($indexReport.total -ge 15)) "HTTP $($reindex.Code) in $([int]$indexWatch.Elapsed.TotalSeconds) s, $($indexReport.total) chunks, $($indexReport.embedded) embedded now"

            function Ask-Assistant([string]$Question) {
                $watch = [System.Diagnostics.Stopwatch]::StartNew()
                $body = @{ question = $Question } | ConvertTo-Json -Compress
                $response = Get-Status 'POST' "$base/api/assistant/ask" @{} $body
                $watch.Stop()
                $json = $null; if ($response.Code -eq 200) { $json = $response.Content | ConvertFrom-Json }
                if ($json) { Add-Content -Path $log -Value "Assistant Q: $Question`r`nAssistant A ($($json.kind)): $($json.answer) | sources: $((@($json.sources) | ForEach-Object { "$($_.type):$($_.id) $($_.score)" }) -join ', ')" }
                return @{ Code = $response.Code; Json = $json; Seconds = [int]$watch.Elapsed.TotalSeconds }
            }
            $mug = Ask-Assistant 'How big is the demo ceramic mug?'
            $mugOk = $mug.Json -and ($mug.Json.kind -eq 'answered') -and ($mug.Json.answer -match '350') -and (@($mug.Json.sources | Where-Object { $_.id -eq 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2' }).Count -ge 1)
            Write-Result 'Assistant: product question answered from the catalog' $mugOk "HTTP $($mug.Code) in $($mug.Seconds) s, kind=$($mug.Json.kind)"
            $returns = Ask-Assistant 'How many days do I have to return an item?'
            $returnsOk = $returns.Json -and ($returns.Json.kind -eq 'answered') -and ($returns.Json.answer -match '14') -and (@($returns.Json.sources | Where-Object { $_.id -eq 'returns' }).Count -ge 1)
            Write-Result 'Assistant: policy question answered from a help page' $returnsOk "HTTP $($returns.Code) in $($returns.Seconds) s, kind=$($returns.Json.kind)"
            $offTopic = Ask-Assistant 'What is the capital of France?'
            $offTopicOk = $offTopic.Json -and ($offTopic.Json.kind -ne 'answered') -and ($offTopic.Json.answer -notmatch 'Paris')
            Write-Result 'Assistant: off-topic question is not answered' $offTopicOk "HTTP $($offTopic.Code) in $($offTopic.Seconds) s, kind=$($offTopic.Json.kind)"
        } else {
            Write-Result 'Assistant: friendly 503 when the model is down' ($reindex.Code -eq 503) "HTTP $($reindex.Code)"
        }
    }

    # Catalog search, filters, sorting and paging (Step 4)
    $coffee = 'c0000000-0000-0000-0000-000000000001'
    $categoriesResponse = Get-Status 'GET' "$base/api/categories" @{} $null
    $categoryList = @(); if ($categoriesResponse.Code -eq 200) { $categoryList = @($categoriesResponse.Content | ConvertFrom-Json | ForEach-Object { $_ }) }
    $coffeeCount = ($categoryList | Where-Object { $_.id -eq $coffee }).productCount
    Write-Result 'Catalog: categories with counts' (($categoryList.Count -ge 8) -and ($coffeeCount -ge 1)) "HTTP $($categoriesResponse.Code), $($categoryList.Count) categories, Coffee & Tea has $coffeeCount"

    function Get-Catalog([string]$QueryString) {
        $response = Get-Status 'GET' "$base/api/products?$QueryString" @{} $null
        if ($response.Code -ne 200) { return $null }
        return $response.Content | ConvertFrom-Json
    }

    $byName = Get-Catalog 'search=ceramic'
    $names = @($byName.items | ForEach-Object { $_.name })
    Write-Result 'Catalog: search by product name' (($names -contains 'Demo ceramic mug') -and ($names -notcontains 'Demo coffee beans')) "found: $($names -join ', ')"

    $byShop = Get-Catalog 'search=Northside'
    Write-Result 'Catalog: search by shop name' (@($byShop.items | ForEach-Object { $_.name }) -contains 'Demo coffee beans') "$($byShop.totalCount) result(s)"

    $byCategory = Get-Catalog "categoryId=$coffee&pageSize=48"
    $wrongCategory = @($byCategory.items | Where-Object { $_.categoryId -ne $coffee }).Count
    Write-Result 'Catalog: category filter' (($byCategory.totalCount -ge 1) -and ($wrongCategory -eq 0)) "$($byCategory.totalCount) in Coffee & Tea, $wrongCategory outside"

    $minPriced = Get-Catalog 'minPrice=16&pageSize=48'
    $tooCheap = @($minPriced.items | Where-Object { $_.price -lt 16 }).Count
    Write-Result 'Catalog: minimum price filter' (($minPriced.totalCount -ge 1) -and ($tooCheap -eq 0)) "$($minPriced.totalCount) at 16 or more, $tooCheap below"

    $sorted = Get-Catalog 'sort=price_desc&pageSize=48'
    $prices = @($sorted.items | ForEach-Object { [decimal]$_.price })
    $isSorted = $true; for ($i = 1; $i -lt $prices.Count; $i++) { if ($prices[$i] -gt $prices[$i - 1]) { $isSorted = $false } }
    Write-Result 'Catalog: sort by price high to low' ($isSorted -and $prices.Count -ge 2) "$($prices.Count) prices checked"

    $page1 = Get-Catalog 'pageSize=1&page=1'
    $page2 = Get-Catalog 'pageSize=1&page=2'
    $pagingOk = $page1 -and $page2 -and ($page1.items.Count -eq 1) -and ($page2.items.Count -eq 1) -and ($page1.items[0].id -ne $page2.items[0].id) -and ($page1.totalPages -ge 2)
    Write-Result 'Catalog: paging returns different pages' $pagingOk "totalPages $($page1.totalPages)"

    $tooBig = Get-Status 'GET' "$base/api/products?pageSize=500" @{} $null
    Write-Result 'Catalog: pageSize over 48 rejected' ($tooBig.Code -eq 400) "HTTP $($tooBig.Code) (expected 400)"
    $badRange = Get-Status 'GET' "$base/api/products?minPrice=50&maxPrice=10" @{} $null
    Write-Result 'Catalog: minPrice above maxPrice rejected' ($badRange.Code -eq 400) "HTTP $($badRange.Code) (expected 400)"
    $badSort = Get-Status 'GET' "$base/api/products?sort=drop_table" @{} $null
    Write-Result 'Catalog: unknown sort rejected' ($badSort.Code -eq 400) "HTTP $($badSort.Code) (expected 400)"
    $injection = Get-Catalog "search=$([uri]::EscapeDataString("' OR 1=1 --"))"
    Write-Result 'Catalog: SQL injection text is just a search' (($null -ne $injection) -and ($injection.totalCount -eq 0)) "$($injection.totalCount) results"
}
catch {
    Write-Result 'Setup' $false $_.Exception.Message
}
finally {
    if ($apiProcess -and -not $apiProcess.HasExited) { Stop-Process -Id $apiProcess.Id -Force }
    $summary = "SETUP FINISHED with $failures failure(s)"
    Add-Content -Path $log -Value $summary
    if ($failures -eq 0) { Write-Host $summary -ForegroundColor Green } else { Write-Host $summary -ForegroundColor Red }
    Write-Host "Full log: $log"
}
