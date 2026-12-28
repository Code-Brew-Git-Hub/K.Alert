$ErrorActionPreference = 'Stop'
Push-Location "$PSScriptRoot/.."
$project = "kalertcheck" + [guid]::NewGuid().ToString("N").Substring(0,8)
function Invoke-Stack {
    docker compose -p $project -f docker-compose.yml -f tests/compose.test.yml @args
    if ($LASTEXITCODE) { throw "Compose failed: $args" }
}
function Assert-Status($url, $expected) {
    $code = Invoke-Stack exec -T api curl -sS --cacert /run/secrets/ca.crt -o /dev/null -w '%{http_code}' -X POST $url
    if ($code -ne $expected) { throw "$url returned $code, expected $expected" }
}
$oldPort = $env:PUBLIC_PORT
$oldBind = $env:PUBLIC_BIND
try {
    $env:PUBLIC_PORT = '18081'
    $env:PUBLIC_BIND = '127.0.0.1'
    Invoke-Stack up --build --wait --wait-timeout 120 --scale worker=2
    Assert-Status 'https://localhost:8081/api/internal/v1/deliveries/claim' 404
    Assert-Status 'https://api:8443/api/internal/v1/deliveries/claim' 401
    Assert-Status 'https://api:8443/api/v1/webhooks/telegram' 404
    Invoke-Stack up -d --wait --no-deps --scale worker=3 worker
    if (@(Invoke-Stack ps -q worker).Count -ne 3) { throw 'Worker scale failed' }
    Invoke-Stack restart api
    Invoke-Stack up --wait --wait-timeout 120 --scale worker=2
    Invoke-Stack ps
} catch {
    Invoke-Stack logs --tail 20
    throw
} finally {
    $env:PUBLIC_PORT = $oldPort
    $env:PUBLIC_BIND = $oldBind
    try { Invoke-Stack down -v } finally { Pop-Location }
}
