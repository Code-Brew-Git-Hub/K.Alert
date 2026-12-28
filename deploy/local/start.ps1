#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $compose = @('compose','-f','docker-compose.yml','-f','local/compose.tunnel.yml')
    $state = 'secrets/local-webhook-url'
    $webhook = Join-Path (Get-Location) 'scripts/telegram-webhook.ps1'
    if (Test-Path $state) { throw 'Run ./local/stop.ps1 before starting a new tunnel.' }
    $status = & $webhook status
    if ($status.Hostname -ne '(none)') { throw 'This bot already has a webhook. Check status first.' }
    if (!$status.CanJoinGroups) { throw 'Enable group joins in BotFather.' }

    docker @compose up -d --build --wait --wait-timeout 180 webhook-proxy worker
    if ($LASTEXITCODE) { throw 'Compose failed. Check docker compose logs api worker.' }

    $running = docker @compose ps --status running -q webhook-tunnel
    if ($LASTEXITCODE) { throw 'Cannot check webhook tunnel.' }
    if (!$running) {
        docker @compose up -d --no-deps --build --force-recreate webhook-tunnel
        if ($LASTEXITCODE) { throw 'Cannot create webhook tunnel.' }
    }

    $base = $null
    for ($i = 0; $i -lt 30; $i++) {
        $event = docker @compose logs --no-color --no-log-prefix webhook-tunnel 2>&1 |
            Where-Object { "$_" -match '^\{.*"type":"run.localhost.tunnel.registered"' } |
            Select-Object -Last 1 | ConvertFrom-Json
        if ($event.type -eq 'run.localhost.tunnel.registered' -and
            $event.data.address -match '^[a-z0-9-]+(?:\.app)?\.lhr\.life$') {
            $base = "https://$($event.data.address)"
            break
        }
        Start-Sleep 2
    }
    if (!$base) { throw 'No localhost.run URL. Check webhook-tunnel logs and run ./local/stop.ps1.' }

    # An unsigned request must reach the API and be rejected before processing.
    $ready = $false
    $lastFailure = 'No response'
    Write-Host "Checking $base/api/v1/webhooks/telegram"
    $deadline = [DateTime]::UtcNow.AddSeconds(120)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $probe = Invoke-WebRequest "$base/api/v1/webhooks/telegram" -Method Post -Body '{}' -ContentType 'application/json' -SkipHttpErrorCheck -TimeoutSec 5 -MaximumRedirection 0
            $lastFailure = "HTTP $($probe.StatusCode)"
            if ($probe.StatusCode -eq 401) {
                $ready = $true
                break
            }
        } catch {
            $cause = $_.Exception.GetBaseException()
            $lastFailure = if ($cause -is [Net.Sockets.SocketException]) {
                "Network/DNS: $($cause.SocketErrorCode)"
            } else {
                $cause.Message
            }
        }
        Start-Sleep 2
    }
    if (!$ready) {
        throw "Webhook probe failed for $base. Expected HTTP 401, got $lastFailure. Webhook not registered. Run ./local/stop.ps1 then ./local/start.ps1 to request a fresh URL."
    }
    Set-Content -LiteralPath $state -Value $base -Encoding ascii
    & $webhook set -BaseUrl $base
    Write-Host "Tunnel ready for @$($status.Bot). Run ./local/stop.ps1 before shutting down Docker."
} finally {
    Pop-Location
}
