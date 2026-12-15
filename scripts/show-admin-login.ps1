# Writes the development admin login (from .NET user secrets) to .local-setup/admin-login.txt (git-ignored).
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root '.local-setup\admin-login.txt'
$secrets = dotnet user-secrets list --project (Join-Path $root 'src\Marketplace.Api') 2>$null
$email = ($secrets | Where-Object { $_ -like 'DevSeed:AdminEmail = *' }) -replace '^DevSeed:AdminEmail = ', ''
$pass = ($secrets | Where-Object { $_ -like 'DevSeed:AdminPassword = *' }) -replace '^DevSeed:AdminPassword = ', ''
Set-Content $out "ADMIN_EMAIL $email`r`nADMIN_PASSWORD $pass"
