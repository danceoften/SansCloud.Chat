<#
.SYNOPSIS
    Read-only discovery scan of known local paths for AI apps, IDE extensions, and CLIs on Windows.
.DESCRIPTION
    Reads the append-only known_paths_registry.json (using portable Windows environment tokens
    such as %USERPROFILE%, %APPDATA%, %LOCALAPPDATA%) plus optional machine-specific local_paths.json,
    then populates InspectAI\ with:
    - inspect_report.md: Markdown summary of detected systems, last activity timestamps, and local directories.
    - detected_paths.json: Structured JSON consumed dynamically by backup_ai_chats.ps1.
#>

[CmdletBinding()]
param(
    [string]$InspectRoot = "",
    [string]$RegistryPath = "",
    [string]$LocalOverridesPath = ""
)

$ErrorActionPreference = "Stop"

if (-not $InspectRoot) {
    $ProjectRoot = Split-Path $PSScriptRoot -Parent
    $InspectRoot = Join-Path $ProjectRoot "Data\InspectAI"
}
if (-not $RegistryPath) {
    $RegistryPath = Join-Path $PSScriptRoot "known_paths_registry.json"
}
if (-not $LocalOverridesPath) {
    $LocalOverridesPath = Join-Path $PSScriptRoot "local_paths.json"
}

if (-not (Test-Path $RegistryPath)) {
    throw "Known paths registry not found at '$RegistryPath'."
}

$RegistryData = Get-Content -Path $RegistryPath -Raw -Encoding UTF8 | ConvertFrom-Json
$SystemsToScan = @($RegistryData.systems)

if (Test-Path $LocalOverridesPath) {
    $LocalData = Get-Content -Path $LocalOverridesPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($LocalData.extra_systems) {
        $SystemsToScan += @($LocalData.extra_systems)
    }
}

New-Item -ItemType Directory -Path $InspectRoot -Force | Out-Null

$ReadmePath = Join-Path $InspectRoot "README.md"
$ReadmeText = @"
# InspectAI

Directory populated by ``inspect_ai_apps.ps1`` from ``known_paths_registry.json`` (plus optional ``local_paths.json``).
Contains read-only discovery outputs of known local paths for agentic apps, IDE extensions, and AI CLIs detected on this Windows PC:
- ``inspect_report.md`` — Human-readable Markdown summary.
- ``detected_paths.json`` — Machine-readable JSON consumed dynamically by ``backup_ai_chats.ps1``.
"@
Set-Content -Path $ReadmePath -Value $ReadmeText -Encoding UTF8

$Timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
$IsoTimestamp = Get-Date -Format "o"
$ReportLines = @(
    "# AI Apps Discovery Report ($Timestamp)"
    ""
    "| System | Type | Status | Last Used | Detected Paths |"
    "| --- | --- | --- | --- | --- |"
)

$JsonSystems = @()
$DetectedCount = 0

foreach ($App in $SystemsToScan) {
    $Found = @()
    $LatestWrite = $null
    $JsonMappings = @()

    foreach ($Map in $App.mappings) {
        $ExpandedPath = [Environment]::ExpandEnvironmentVariables($Map.source)
        $Exists = Test-Path $ExpandedPath
        $MatchedFiles = @()

        if ($Exists) {
            $AllFiles = Get-ChildItem -Path $ExpandedPath -File -Recurse -ErrorAction SilentlyContinue
            if ($Map.exclude_dirs) {
                $ExDirs = @($Map.exclude_dirs | Where-Object { $_ })
                if ($ExDirs.Count -gt 0) {
                    $AllFiles = $AllFiles | Where-Object {
                        $full = $_.FullName
                        $excluded = $false
                        foreach ($ex in $ExDirs) {
                            if ($full -match "(^|\\)$([regex]::Escape($ex))(\\|$)") { $excluded = $true; break }
                        }
                        -not $excluded
                    }
                }
            }
            if ($Map.file_filter) {
                $Filters = @($Map.file_filter | Where-Object { $_ })
                if ($Filters.Count -gt 0) {
                    $AllFiles = $AllFiles | Where-Object {
                        $name = $_.Name
                        $hit = $false
                        foreach ($f in $Filters) {
                            if ($name -like $f) { $hit = $true; break }
                        }
                        $hit
                    }
                }
            }

            $MatchedFiles = @($AllFiles | Select-Object -ExpandProperty FullName)
            $CountLabel = if ($Map.inspect_only) { "inspect-only" } else { "$($MatchedFiles.Count) files" }
            $Found += "``$ExpandedPath`` ($CountLabel)"

            $NewestFile = $AllFiles | Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($NewestFile -and (-not $LatestWrite -or $NewestFile.LastWriteTime -gt $LatestWrite)) {
                $LatestWrite = $NewestFile.LastWriteTime
            }
        }

        $JsonMappings += [PSCustomObject]@{
            source              = $ExpandedPath
            source_template     = $Map.source
            sub_dir             = $Map.sub_dir
            file_filter         = if ($Map.file_filter) { @($Map.file_filter) } else { @() }
            exclude_dirs        = if ($Map.exclude_dirs) { @($Map.exclude_dirs) } else { @() }
            exists              = [bool]$Exists
            inspect_only        = [bool]$Map.inspect_only
            era                 = if ($Map.era) { $Map.era } else { "current" }
            added_at            = if ($Map.added_at) { $Map.added_at } else { "2026-12-28" }
            matched_files_count = $MatchedFiles.Count
            matched_files       = $MatchedFiles
        }
    }

    $IsDetected = $Found.Count -gt 0
    if ($IsDetected) {
        $DetectedCount++
        $Status = "Detected"
        $LastUsedText = if ($LatestWrite) { $LatestWrite.ToString("yyyy-MM-dd HH:mm") } else { "-" }
        $PathsText = $Found -join "<br>"
    } else {
        $Status = "Not present"
        $LastUsedText = "-"
        $PathsText = "-"
    }

    $ReportLines += "| $($App.name) | $($App.type) | $Status | $LastUsedText | $PathsText |"

    $JsonSystems += [PSCustomObject]@{
        folder_name            = $App.folder_name
        name                   = $App.name
        app_name               = $App.app_name
        type                   = $App.type
        description            = $App.description
        backup_enabled         = [bool]$App.backup_enabled
        require_process_closed = if ($App.require_process_closed) { $App.require_process_closed } else { $null }
        detected               = [bool]$IsDetected
        last_used              = $LastUsedText
        mappings               = $JsonMappings
    }
}

$ReportPath = Join-Path $InspectRoot "inspect_report.md"
Set-Content -Path $ReportPath -Value ($ReportLines -join "`n") -Encoding UTF8

$JsonPayload = [PSCustomObject]@{
    schema_version = "1.1"
    generated_at   = $IsoTimestamp
    systems        = $JsonSystems
}
$JsonPath = Join-Path $InspectRoot "detected_paths.json"
Set-Content -Path $JsonPath -Value ($JsonPayload | ConvertTo-Json -Depth 6) -Encoding UTF8

Write-Output "Discovery complete: $DetectedCount systems detected. Report: $ReportPath | JSON: $JsonPath"
