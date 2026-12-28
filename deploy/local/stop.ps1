#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $compose = @('compose','-f','docker-compose.yml','-f','local/compose.tunnel.yml')
    $state = 'secrets/local-webhook-url'
    $webhook = Join-Path (Get-Location) 'scripts/telegram-webhook.ps1'
    if (Test-Path $state) {
        $base = (Get-Content $state -Raw).Trim()
        & $webhook delete -BaseUrl $base
        Remove-Item -LiteralPath $state
    }
    docker @compose rm -sf webhook-tunnel webhook-proxy
    if ($LASTEXITCODE) { throw 'Failed to remove the tunnel containers.' }
} finally {
    Pop-Location
}
