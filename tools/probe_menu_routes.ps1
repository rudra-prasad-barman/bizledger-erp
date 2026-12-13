<#
.SYNOPSIS
  Route probe: opens every visible menu link (tbl_manu, islock = false, endpoint not null) as a
  logged-in user and reports every link that does not open a real page.

.DESCRIPTION
  1. Reads the menu rows from PostgreSQL with psql (host/port/db/user from BizLedger.Web\appsettings.json,
     password from ERP_DB_PASSWORD; never printed).
  2. Logs in through the same login form the browser uses (GET /Account/Login, antiforgery token if
     the form has one, POST userName/password/companyId) and keeps the cookie session.
  3. GETs every endpoint (follows redirects) and records menu_id, name, endpoint, HTTP status, final URL.
  4. Prints the FAIL rows: 4xx/5xx, AccessDenied, redirect to login, error page, empty page,
     "module implementation" placeholder page. Writes all rows to a CSV.

  Only GET requests are sent to menu pages. Nothing is written to the database by this script.

  Website login (never printed or stored by this script):
    ERP_PROBE_USER / ERP_PROBE_PASSWORD from the process environment or, if absent, from the
    Windows *user* environment (HKCU\Environment). Set them in your own terminal, e.g.:
      [Environment]::SetEnvironmentVariable('ERP_PROBE_USER','admin','User')
      $p = Read-Host 'Website password' -AsSecureString
      [Environment]::SetEnvironmentVariable('ERP_PROBE_PASSWORD',
          [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($p)),'User')
    Remove afterwards:  [Environment]::SetEnvironmentVariable('ERP_PROBE_PASSWORD',$null,'User')

.EXAMPLE
  powershell -File tools\probe_menu_routes.ps1 -BaseUrl http://localhost:5287
#>
param(
    [string]$BaseUrl = "http://localhost:5287",
    [int]$CompanyId = 1,
    [string]$AppSettings = (Join-Path $PSScriptRoot "..\BizLedger.Web\appsettings.json"),
    [string]$Psql = "C:\Program Files\PostgreSQL\16\bin\psql.exe",
    [string]$OutCsv = (Join-Path ([IO.Path]::GetTempPath()) "probe_menu_routes_result.csv"),
    [int]$TimeoutSeconds = 60
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Net.Http

function Get-Setting([string]$name) {
    $value = [Environment]::GetEnvironmentVariable($name, "Process")
    if ([string]::IsNullOrWhiteSpace($value)) { $value = [Environment]::GetEnvironmentVariable($name, "User") }
    return $value
}

# ---------------------------------------------------------------- 1. menu rows from the DB
$settings = Get-Content -Raw $AppSettings | ConvertFrom-Json
$cs = $settings.ConnectionStrings.ErpDb
if (-not $cs) { $cs = $settings.ConnectionStrings.Erp }
$parts = @{}
foreach ($pair in ($cs -split ';')) {
    $kv = $pair -split '=', 2
    if ($kv.Count -eq 2) { $parts[$kv[0].Trim().ToLowerInvariant()] = $kv[1].Trim() }
}
$dbHost = if ($parts['host']) { $parts['host'] } else { 'localhost' }
$dbPort = if ($parts['port']) { $parts['port'] } else { '5432' }
$dbName = $parts['database']
$dbUser = if ($parts['username']) { $parts['username'] } else { $parts['user id'] }

$dbPassword = Get-Setting "ERP_DB_PASSWORD"
if ([string]::IsNullOrWhiteSpace($dbPassword)) { throw "Set ERP_DB_PASSWORD (database password) first." }
$previousPg = $env:PGPASSWORD
$env:PGPASSWORD = $dbPassword
try {
    $query = "SELECT m.menu_id, m.menu_name, m.menu_api_endpoint FROM tbl_manu m " +
             "WHERE NOT m.islock AND m.menu_api_endpoint IS NOT NULL ORDER BY m.menu_upper_code, m.display_order, m.menu_id"
    $raw = & $Psql -X -w -h $dbHost -p $dbPort -U $dbUser -d $dbName -A -t -F "`t" -c $query
    if ($LASTEXITCODE -ne 0) { throw "psql failed reading tbl_manu." }
}
finally {
    if ($null -eq $previousPg) { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue } else { $env:PGPASSWORD = $previousPg }
    $dbPassword = $null
}
$menus = foreach ($line in $raw) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    $f = $line -split "`t"
    [pscustomobject]@{ MenuId = [int]$f[0]; Name = $f[1]; Endpoint = $f[2] }
}
Write-Output "Menu rows to probe: $(@($menus).Count)"

# ---------------------------------------------------------------- 2. log in
$loginUser = Get-Setting "ERP_PROBE_USER"
$loginPassword = Get-Setting "ERP_PROBE_PASSWORD"
if ([string]::IsNullOrWhiteSpace($loginUser) -or [string]::IsNullOrWhiteSpace($loginPassword)) {
    throw "Set ERP_PROBE_USER and ERP_PROBE_PASSWORD (website login) first - see the script header."
}

$handler = New-Object System.Net.Http.HttpClientHandler
$handler.CookieContainer = New-Object System.Net.CookieContainer
$handler.UseCookies = $true
$handler.AllowAutoRedirect = $true
$handler.MaxAutomaticRedirections = 10
$client = New-Object System.Net.Http.HttpClient($handler)
$client.Timeout = [TimeSpan]::FromSeconds($TimeoutSeconds)
$client.BaseAddress = New-Object System.Uri($BaseUrl.TrimEnd('/') + '/')

try {
    $loginPage = $client.GetAsync("Account/Login?showForm=true").GetAwaiter().GetResult()
    $loginHtml = $loginPage.Content.ReadAsStringAsync().GetAwaiter().GetResult()
}
catch {
    throw "The app is not reachable at $BaseUrl. Start it first (dotnet run --project BizLedger.Web --launch-profile http)."
}

$form = New-Object 'System.Collections.Generic.List[System.Collections.Generic.KeyValuePair[string,string]]'
$tokenMatch = [regex]::Match($loginHtml, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
if ($tokenMatch.Success) {
    $form.Add((New-Object 'System.Collections.Generic.KeyValuePair[string,string]' '__RequestVerificationToken', $tokenMatch.Groups[1].Value))
}
$form.Add((New-Object 'System.Collections.Generic.KeyValuePair[string,string]' 'userName', $loginUser))
$form.Add((New-Object 'System.Collections.Generic.KeyValuePair[string,string]' 'password', $loginPassword))
$form.Add((New-Object 'System.Collections.Generic.KeyValuePair[string,string]' 'companyId', "$CompanyId"))
$content = New-Object System.Net.Http.FormUrlEncodedContent(,$form)
$loginResponse = $client.PostAsync("Account/Login", $content).GetAwaiter().GetResult()
$loginBody = $loginResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult()
$loginPassword = $null
$form = $null
if (-not $loginResponse.IsSuccessStatusCode -or $loginBody -notmatch '"success"\s*:\s*true') {
    throw "Login failed (HTTP $([int]$loginResponse.StatusCode)). Check ERP_PROBE_USER / ERP_PROBE_PASSWORD / -CompanyId."
}
Write-Output "Logged in as '$loginUser' (company $CompanyId)."

# ---------------------------------------------------------------- 3. probe every endpoint
$results = foreach ($menu in $menus) {
    $status = 0; $finalUrl = ''; $reason = ''; $length = 0
    try {
        $response = $client.GetAsync($menu.Endpoint.TrimStart('/')).GetAwaiter().GetResult()
        $status = [int]$response.StatusCode
        $finalUrl = $response.RequestMessage.RequestUri.PathAndQuery
        $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $length = $body.Length
        $finalPath = $response.RequestMessage.RequestUri.AbsolutePath

        if ($status -ge 400) { $reason = "HTTP $status" }
        elseif ($finalPath -match '(?i)^/Account/AccessDenied') { $reason = 'AccessDenied' }
        elseif ($finalPath -match '(?i)^/Account/Login') { $reason = 'redirected to login' }
        elseif ($body -match 'An error occurred while processing your request') { $reason = 'error page' }
        elseif ($body -match 'This menu is ready for its module implementation') { $reason = 'placeholder page' }
        elseif ($length -lt 500 -or $body -notmatch '(?i)<html') { $reason = 'empty / not a page' }
    }
    catch {
        $reason = "request failed: $($_.Exception.GetBaseException().Message)"
    }

    [pscustomobject]@{
        MenuId   = $menu.MenuId
        Name     = $menu.Name
        Endpoint = $menu.Endpoint
        Status   = $status
        FinalUrl = $finalUrl
        Bytes    = $length
        Result   = if ($reason) { 'FAIL' } else { 'OK' }
        Reason   = $reason
    }
}
$client.Dispose()

# ---------------------------------------------------------------- 4. report
$results | Export-Csv -NoTypeInformation -Encoding UTF8 -Path $OutCsv
$fails = @($results | Where-Object Result -eq 'FAIL')
Write-Output ""
Write-Output "Probed: $(@($results).Count)   OK: $(@($results).Count - $fails.Count)   FAIL: $($fails.Count)"
Write-Output "All rows: $OutCsv"
Write-Output ""
if ($fails.Count -gt 0) {
    Write-Output "=== FAIL rows ==="
    $fails | Format-Table MenuId, Name, Endpoint, Status, FinalUrl, Reason -AutoSize -Wrap | Out-String -Width 250
    exit 1
}
Write-Output "=== FAIL rows: none ==="
exit 0
