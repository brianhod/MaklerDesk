# Import the original development settings without putting secrets in the source tree.
[CmdletBinding()]
param([Parameter(Mandatory, Position = 0)] [string] $From)

$ErrorActionPreference = 'Stop'
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$projectFile = Join-Path $PSScriptRoot 'MaklerDesk/MaklerDesk.csproj'
$secretsId = ([xml](Get-Content -LiteralPath $projectFile -Raw)).Project.PropertyGroup.UserSecretsId
$source = Get-Item -LiteralPath $From
if ($source.PSIsContainer) {
    $source = Get-Item -LiteralPath (Join-Path $source.FullName 'MaklerDesk/appsettings.json')
}
if ($source.Extension -eq '.zip') {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($source.FullName)
    try {
        $items = @($zip.Entries | Where-Object { $_.FullName -match '(^|/)MaklerDesk/appsettings\.json$' })
        if ($items.Count -ne 1 -or $items[0].Length -gt 1MB) {
            throw 'Select the original project ZIP or the original MaklerDesk/appsettings.json file.'
        }
        $reader = [IO.StreamReader]::new($items[0].Open())
        try { $raw = $reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $zip.Dispose() }
} else {
    $raw = Get-Content -LiteralPath $source.FullName -Encoding UTF8 -Raw
}
try { $config = $raw | ConvertFrom-Json } catch { throw 'The original settings must be valid JSON.' }

$values = @{
    'ConnectionStrings:Firebird' = $config.ConnectionStrings.Firebird
    'Jwt:SigningKey'             = $config.Jwt.SigningKey
    'Jwt:ReaderSecret'           = $config.Jwt.ReaderSecret
    'Jwt:WriterSecret'           = $config.Jwt.WriterSecret
    'Syncfusion:LicenseKey'      = $config.Syncfusion.LicenseKey
}
$lines = & dotnet user-secrets list --json --id $secretsId
if ($LASTEXITCODE -ne 0) { throw 'Failed to read .NET user secrets. Check your .NET 11 SDK installation.' }
try {
    $present = ($lines | Where-Object { $_ -notmatch '^\s*//' }) -join "`n" | ConvertFrom-Json
} catch { throw 'Could not parse the local secret store. No settings were changed.' }
$pending = @{}
foreach ($name in $values.Keys) {
    if ([string]::IsNullOrWhiteSpace($present.$name) -and ![string]::IsNullOrWhiteSpace($values[$name])) {
        $pending[$name] = $values[$name]
    }
}
foreach ($name in $values.Keys) {
    if ($name -ne 'Syncfusion:LicenseKey' -and !$pending.ContainsKey($name) -and [string]::IsNullOrWhiteSpace($present.$name)) {
        throw "Missing $name in both locations. Select the original ZIP or follow README.md."
    }
}
if ($pending.Count -gt 0) {
    $pending | ConvertTo-Json -Compress | & dotnet user-secrets set --id $secretsId | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Failed to save development settings.' }
}
Write-Host "Imported $($pending.Count) local setting(s). Existing values were preserved."
Write-Host 'Start your existing Firebird instance, then run dotnet run --project MaklerDesk.'
