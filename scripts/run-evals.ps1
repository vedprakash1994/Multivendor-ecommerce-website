# Runs the AI evals against the local Ollama model and writes evals\reports\latest.md.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
New-Item -ItemType Directory -Force -Path (Join-Path $root '.local-setup') | Out-Null
$log = Join-Path $root '.local-setup\evals-log.txt'

$port = 11434
if (Test-Path '.env') {
    foreach ($line in Get-Content '.env') { if ($line -match '^\s*OLLAMA_PORT\s*=\s*(\d+)') { $port = [int]$Matches[1] } }
}
$model = 'llama3.2:3b'
if ($args.Count -gt 0) { $model = $args[0] }

"Evals started $(Get-Date -Format s) with $model on port $port" | Set-Content -Path $log -Encoding UTF8
# Write the log as UTF-8 (Tee-Object in Windows PowerShell 5 writes UTF-16).
& dotnet run --project evals/Marketplace.Evals -- --endpoint "http://localhost:$port" --model $model --out evals/reports 2>&1 |
    ForEach-Object { $line = "$_"; Write-Host $line; Add-Content -Path $log -Value $line -Encoding UTF8 }
"EVALS EXIT CODE $LASTEXITCODE" | Add-Content -Path $log -Encoding UTF8
