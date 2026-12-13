param(
    [Parameter(Mandatory = $true)]
    [string]$Database,
    [Parameter(Mandatory = $true)]
    [string]$User,
    [Parameter(Mandatory = $true)]
    [string]$OutputDir,
    [string]$HostName = "localhost",
    [int]$Port = 5432
)

$ErrorActionPreference = "Stop"

$password = $env:ERP_DB_PASSWORD
$previousPgPassword = $env:PGPASSWORD
if ([string]::IsNullOrWhiteSpace($password)) {
    $password = $previousPgPassword
}
if ([string]::IsNullOrWhiteSpace($password)) {
    throw "Set ERP_DB_PASSWORD or PGPASSWORD in the environment before running this script."
}

$env:PGPASSWORD = $password
try {
    foreach ($tool in @("pg_dump", "psql")) {
        if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
            throw "$tool must be available on PATH."
        }
    }

    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    $schemaPath = Join-Path $OutputDir "schema_only.sql"
    $dataPath = Join-Path $OutputDir "data_only.sql"
    $fullPath = Join-Path $OutputDir "full_backup.dump"
    $countsPath = Join-Path $OutputDir "row_counts_before.txt"
    foreach ($path in @($schemaPath, $dataPath, $fullPath, $countsPath)) {
        if (Test-Path -LiteralPath $path) {
            throw "A backup output already exists: $path"
        }
    }

    $common = @("-h", $HostName, "-p", $Port, "-U", $User, "-d", $Database, "-w")
    $countTemplatesSql = @"
SELECT format(
    'SELECT %L AS table_name, count(*)::bigint AS row_count FROM %I.%I',
    schemaname || '.' || tablename, schemaname, tablename)
  FROM pg_tables
 WHERE schemaname NOT IN ('pg_catalog', 'information_schema')
 ORDER BY schemaname, tablename
"@
    $templates = @(& psql -X -w -v ON_ERROR_STOP=1 -A -t @common -c $countTemplatesSql)
    if ($LASTEXITCODE -ne 0 -or $templates.Count -eq 0) {
        throw "Could not enumerate user tables for the exact row-count baseline."
    }

    $countSql = $templates -join " UNION ALL "
    $counts = @(& psql -X -w -v ON_ERROR_STOP=1 -A -t -F "`t" @common -c $countSql)
    if ($LASTEXITCODE -ne 0 -or $counts.Count -ne $templates.Count) {
        throw "Could not capture exact row counts for every user table."
    }

    $header = "table_name" + "`t" + "exact_row_count"
    @($header) + $counts | Set-Content -LiteralPath $countsPath -Encoding UTF8

    & pg_dump @common --no-owner --no-privileges --schema-only -f $schemaPath
    if ($LASTEXITCODE -ne 0) {
        throw "Schema-only pg_dump failed."
    }

    & pg_dump @common --no-owner --no-privileges --data-only --inserts -f $dataPath
    if ($LASTEXITCODE -ne 0) {
        throw "Data-only pg_dump failed."
    }

    & pg_dump @common --no-owner --no-privileges -Fc -f $fullPath
    if ($LASTEXITCODE -ne 0) {
        throw "Custom-format full pg_dump failed."
    }

    Write-Output "Database backup files created in $OutputDir"
    Write-Output "Exact user-table row counts captured: $($counts.Count)"
}
finally {
    if ([string]::IsNullOrWhiteSpace($previousPgPassword)) {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    }
    else {
        $env:PGPASSWORD = $previousPgPassword
    }
    $password = $null
}
