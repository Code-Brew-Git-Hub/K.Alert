$ErrorActionPreference = 'Stop'
$gitRoot = Split-Path (Split-Path (Get-Command git.exe).Source)
$bash = Join-Path $gitRoot 'bin\bash.exe'
Push-Location $PSScriptRoot
try {
    & $bash ./setup.sh
    if ($LASTEXITCODE) { throw 'Deployment setup failed' }
} finally {
    Pop-Location
}
