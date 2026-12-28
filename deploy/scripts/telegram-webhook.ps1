#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position=0)]
    [ValidateSet('status','set','delete')]
    [string]$Action,
    [uri]$BaseUrl,
    [switch]$Replace
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$path = '/api/v1/webhooks/telegram'
$token = [IO.File]::ReadAllText((Join-Path $root 'secrets/telegram_bot_token')).Trim()
if ($token -notmatch '^\d+:[A-Za-z0-9_-]+$') { throw 'Check deploy/secrets/telegram_bot_token.' }

function Invoke-TelegramMethod([string]$Method, [hashtable]$Payload = @{}) {
    try {
        $response = Invoke-RestMethod -Method Post -Uri "https://api.telegram.org/bot$token/$Method" -ContentType 'application/json' -Body ($Payload | ConvertTo-Json -Compress) -TimeoutSec 20 -MaximumRedirection 0 -Verbose:$false -Debug:$false
    } catch {
        # The request URI contains the bot token. Never print the original error.
        throw "Telegram $Method failed. Check network access, bot token and parameters."
    }
    if (!$response.ok) { throw "Telegram rejected $Method." }
    return $response.result
}

$bot = Invoke-TelegramMethod getMe
$info = Invoke-TelegramMethod getWebhookInfo
if ($Action -eq 'status') {
    [pscustomobject]@{
        Bot = $bot.username
        CanJoinGroups = $bot.can_join_groups
        Hostname = if ($info.url) { ([uri]$info.url).Host } else { '(none)' }
        PendingUpdates = $info.pending_update_count
        LastError = $info.last_error_message
    }
    return
}

if (!$BaseUrl -or !$BaseUrl.IsAbsoluteUri -or $BaseUrl.Scheme -ne 'https' -or
    $BaseUrl.AbsolutePath -ne '/' -or $BaseUrl.UserInfo -or $BaseUrl.Query -or
    $BaseUrl.Fragment -or $BaseUrl.Port -notin 443,80,88,8443) {
    throw 'Provide -BaseUrl https://your-public-host without a path.'
}
$url = $BaseUrl.GetLeftPart([UriPartial]::Authority) + $path
if ($Action -eq 'delete') {
    if (!$info.url) { return }
    if ($info.url -cne $url) { throw 'Refusing to delete a different webhook.' }
    $null = Invoke-TelegramMethod deleteWebhook
} else {
    if ($info.url -and $info.url -cne $url -and !$Replace) {
        throw 'A different webhook is already active. Check status before using -Replace.'
    }
    if (!$bot.can_join_groups) { throw 'Enable group joins in BotFather.' }
    $name = $env:BOT_USERNAME
    if (!$name) {
        $entry = Get-Content (Join-Path $root '.env') | Where-Object { $_ -match '^\s*(export\s+)?BOT_USERNAME\s*=' } | Select-Object -Last 1
        $name = (($entry -split '=',2)[1] -replace '\s+#.*$','').Trim().Trim('"',"'")
    }
    if ($name -ne $bot.username) { throw "Set BOT_USERNAME=$($bot.username) and recreate the API container." }
    $secret = [IO.File]::ReadAllText((Join-Path $root 'secrets/telegram_webhook_secret')).Trim()
    if ($secret -notmatch '^[a-zA-Z0-9_-]{1,256}$') { throw 'Invalid telegram_webhook_secret.' }
    $null = Invoke-TelegramMethod setWebhook @{url=$url; secret_token=$secret; allowed_updates=@('message')}
}
$verified = Invoke-TelegramMethod getWebhookInfo
if (($Action -eq 'set' -and $verified.url -cne $url) -or ($Action -eq 'delete' -and $verified.url)) {
    throw 'Webhook verification failed. Run status.'
}
Write-Host "Telegram webhook $Action verified for @$($bot.username)."
