<#
.SYNOPSIS
    Incremental backup of AI assistant chats and logs to BackupChat\.
.DESCRIPTION
    Reads detected system mappings dynamically from InspectAI\detected_paths.json
    (running inspect_ai_apps.ps1 automatically if the JSON file is missing).
    Performs an incremental copy using robocopy (/E /XJ without /MIR or /PURGE) so
    conversations are preserved even if deleted from their original C:\ directories.
    Also supports -PruneNonMatching (with optional -DryRun) to remove legacy non-chat files
    from BackupChat\ that do not match the allowed file_filter / exclude_dirs in the registry.
#>

[CmdletBinding()]
param(
    [string]$BackupRoot = "",
    [string]$DetectedPathsJson = "",
    [string]$InspectScript = "",
    [switch]$PruneNonMatching,
    [switch]$DryRun,
    [switch]$DeepBackup
)

$ErrorActionPreference = "Stop"

if (-not $BackupRoot) {
    $ProjectRoot = Split-Path $PSScriptRoot -Parent
    $BackupRoot = Join-Path $ProjectRoot "Data\BackupChat"
}
if (-not $DetectedPathsJson) {
    $ProjectRoot = Split-Path $PSScriptRoot -Parent
    $DetectedPathsJson = Join-Path $ProjectRoot "Data\InspectAI\detected_paths.json"
}
if (-not $InspectScript) {
    $InspectScript = Join-Path $PSScriptRoot "inspect_ai_apps.ps1"
}

if (-not (Test-Path $DetectedPathsJson)) {
    if (Test-Path $InspectScript) {
        Write-Output "detected_paths.json not found. Running discovery script first..."
        & $InspectScript | Out-Null
    } else {
        throw "Detected paths JSON not found at '$DetectedPathsJson' and inspect script not found at '$InspectScript'."
    }
}

$DiscoveryData = Get-Content -Path $DetectedPathsJson -Raw -Encoding UTF8 | ConvertFrom-Json

if ($PruneNonMatching) {
    if (-not (Test-Path $BackupRoot)) {
        Write-Output "PRUNE_TOTAL=0"
        Write-Output "BackupRoot '$BackupRoot' does not exist."
        return
    }

    $PruneSummary = @()
    $TotalToRemove = 0

    foreach ($Target in $DiscoveryData.systems) {
        $TargetDir = Join-Path $BackupRoot $Target.folder_name
        if (-not (Test-Path $TargetDir)) { continue }

        $ActiveMappings = @()
        if ($Target.backup_enabled -eq $true) {
            $ActiveMappings = @($Target.mappings | Where-Object { -not $_.inspect_only })
        }

        $AllTargetFiles = Get-ChildItem -Path $TargetDir -File -Recurse -Force -ErrorAction SilentlyContinue
        $KeepCount = 0
        $RemoveList = @()

        foreach ($File in $AllTargetFiles) {
            $RelPath = $File.FullName.Substring($TargetDir.Length).TrimStart('\')

            # Always preserve system root documentation & sync log
            if ($RelPath -eq "README.md" -or $RelPath -eq "sync_log.md") {
                $KeepCount++
                continue
            }

            $MatchedMapping = $null
            foreach ($Map in $ActiveMappings) {
                $SubPrefix = $Map.sub_dir.Trim('\')
                if ($RelPath -eq $SubPrefix -or $RelPath.StartsWith("$SubPrefix\", [StringComparison]::OrdinalIgnoreCase)) {
                    $MatchedMapping = $Map
                    break
                }
            }

            if ($null -eq $MatchedMapping) {
                $RemoveList += $File
                continue
            }

            $InSubRel = $RelPath.Substring($MatchedMapping.sub_dir.Trim('\').Length).TrimStart('\')

            $Excluded = $false
            if ($MatchedMapping.exclude_dirs) {
                foreach ($ExDir in @($MatchedMapping.exclude_dirs | Where-Object { $_ })) {
                    if ($InSubRel -match "(^|\\)$([regex]::Escape($ExDir))(\\|$)") {
                        $Excluded = $true
                        break
                    }
                }
            }

            if ($Excluded) {
                $RemoveList += $File
                continue
            }

            $FilterHit = $true
            if ($MatchedMapping.file_filter) {
                $Filters = @($MatchedMapping.file_filter | Where-Object { $_ })
                if ($Filters.Count -gt 0) {
                    $FilterHit = $false
                    foreach ($F in $Filters) {
                        if ($File.Name -like $F) {
                            $FilterHit = $true
                            break
                        }
                    }
                }
            }

            if ($FilterHit) {
                $KeepCount++
            } else {
                $RemoveList += $File
            }
        }

        if (-not $DryRun) {
            foreach ($FileToRemove in $RemoveList) {
                Remove-Item -Path $FileToRemove.FullName -Force
            }
            # Clean up empty directories bottom-up (including hidden .git directories)
            Get-ChildItem -Path $TargetDir -Directory -Recurse -Force -ErrorAction SilentlyContinue |
                Sort-Object { $_.FullName.Length } -Descending |
                ForEach-Object {
                    if ((Get-ChildItem -Path $_.FullName -Force -ErrorAction SilentlyContinue | Measure-Object).Count -eq 0) {
                        Remove-Item -Path $_.FullName -Force
                    }
                }

            if ($RemoveList.Count -gt 0) {
                $Timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
                $SyncLogPath = Join-Path $TargetDir "sync_log.md"
                if (Test-Path $SyncLogPath) {
                    Add-Content -Path $SyncLogPath -Value "- **$Timestamp** — Pruned non-matching files: $($RemoveList.Count) | Kept: $KeepCount" -Encoding UTF8
                }
            }
        }

        $TotalToRemove += $RemoveList.Count
        $PruneSummary += [PSCustomObject]@{
            System = $Target.folder_name
            Action = if ($DryRun) { "WouldRemove" } else { "Removed" }
            Count  = $RemoveList.Count
            Kept   = $KeepCount
        }
    }

    Write-Output "PRUNE_TOTAL=$TotalToRemove"
    $ModeLabel = if ($DryRun) { "DRY-RUN" } else { "APPLIED" }
    Write-Output "=== Prune ($ModeLabel) completed in: $BackupRoot ==="
    $PruneSummary | Format-Table -AutoSize
    return
}

$Targets = @($DiscoveryData.systems | Where-Object { $_.backup_enabled -eq $true })

if ($Targets.Count -eq 0) {
    Write-Warning "No backup-enabled systems found in $DetectedPathsJson."
    return
}

New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null

$Summary = @()

foreach ($Target in $Targets) {
    $TargetDir = Join-Path $BackupRoot $Target.folder_name
    New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null

    $BackupMappings = @($Target.mappings | Where-Object { -not $_.inspect_only })
    $SourcesList = ($BackupMappings | ForEach-Object { "- ``$($_.source)`` -> ``$($_.sub_dir)``" }) -join "`n"
    $ReadmeContent = @"
# $($Target.app_name)

- **Type:** $($Target.type)
- **Description:** $($Target.description)

## Original Synchronized Paths
$SourcesList

> Incremental backup generated by ``backup_ai_chats.ps1`` from ``detected_paths.json`` (files deleted on ``C:`` are preserved in this folder).
"@

    $ReadmePath = Join-Path $TargetDir "README.md"
    Set-Content -Path $ReadmePath -Value $ReadmeContent -Encoding UTF8

    $CopiedCount = 0
    $SkippedCount = 0
    $ErrorCount = 0
    $SkipReason = ""

    if ($Target.require_process_closed) {
        $RunningProc = Get-Process -Name $Target.require_process_closed -ErrorAction SilentlyContinue
        if ($RunningProc) {
            Write-Warning "$($Target.folder_name): process '$($Target.require_process_closed).exe' is running. Skipping SQLite backup to prevent DB corruption."
            $SkippedCount = $BackupMappings.Count
            $SkipReason = " ($($Target.require_process_closed).exe running)"
        }
    }

    if (-not $SkipReason) {
        foreach ($Map in $BackupMappings) {
            $Src = $Map.source
            $Dst = Join-Path $TargetDir $Map.sub_dir

            if (-not (Test-Path $Src)) {
                $SkippedCount++
                continue
            }

            New-Item -ItemType Directory -Path $Dst -Force | Out-Null
            $RobocopyArgs = @($Src, $Dst)
            if (-not $DeepBackup -and $Map.file_filter) {
                $Filters = @($Map.file_filter | Where-Object { $_ })
                if ($Filters.Count -gt 0) {
                    $RobocopyArgs += $Filters
                }
            }
            $DepthFlag = if ($DeepBackup) { "/E" } else { "/S" }
            $RobocopyArgs += @($DepthFlag, "/XJ", "/R:1", "/W:1", "/NP", "/NFL", "/NDL")
            if (-not $DeepBackup -and $Map.exclude_dirs) {
                $ExDirs = @($Map.exclude_dirs | Where-Object { $_ })
                if ($ExDirs.Count -gt 0) {
                    $RobocopyArgs += "/XD"
                    $RobocopyArgs += $ExDirs
                }
            }

            & robocopy @RobocopyArgs | Out-Null
            $ExitCode = $LASTEXITCODE

            if ($ExitCode -ge 8) {
                Write-Warning "Robocopy error ($ExitCode) on: $Src"
                $ErrorCount++
            } else {
                $CopiedCount++
            }
        }
    }

    $Timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    $SyncLogPath = Join-Path $TargetDir "sync_log.md"
    if (-not (Test-Path $SyncLogPath)) {
        Set-Content -Path $SyncLogPath -Value "# Sync Log - $($Target.app_name)`n" -Encoding UTF8
    }
    $ModeTag = if ($DeepBackup) { " [Mode: Deep]" } else { " [Mode: Standard]" }
    $LogEntry = "- **$Timestamp** — Folders synced: $CopiedCount | Skipped: $SkippedCount | Errors: $ErrorCount$SkipReason$ModeTag"
    Add-Content -Path $SyncLogPath -Value $LogEntry -Encoding UTF8

    $Summary += [PSCustomObject]@{
        System  = $Target.folder_name
        Synced  = $CopiedCount
        Skipped = $SkippedCount
        Errors  = $ErrorCount
    }
}

Write-Output "=== Backup completed in: $BackupRoot ==="
$Summary | Format-Table -AutoSize
