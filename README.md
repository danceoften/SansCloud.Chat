<p align="center">
  <img src="SansCloud.Chat.svg" alt="SansCloud.Chat — Your Chat. Your Brain." width="640" />
</p>

# SansCloud.Chat

A Windows utility project under the **SansCloud** suite for discovering, incrementally backing up, and browsing local **AI chats** (conversations, transcripts, and chat SQLite databases) from AI coding assistants and agentic desktop apps.

> [!IMPORTANT]
> **System Requirements — Windows Only:** This project is designed **exclusively for Windows**. Even if PowerShell is installed on Linux, macOS, or Android, these scripts cannot run on those platforms because they rely on Windows-specific paths (`%USERPROFILE%`, `%APPDATA%`, `C:\` and `D:\` drives) and the native `robocopy` utility.

## Chats vs. Technical Logs
- **Primary focus — Chats:** Human–AI conversations stored as `.jsonl` / `.json` transcripts (e.g., Antigravity Desktop, Gemini CLI, Qwen Code, Amazon Q, Claude Code) or SQLite databases (`opencode.db`, VS Code `state.vscdb`).
- **Secondary — Technical Logs:** Application/debug logs (`.log`, checkpoints, shadow git repos) are excluded by default in **Standard** backup mode to keep the archive clean and readable, and can be included on demand via the **Deep** backup mode (`-DeepBackup`).

## Project Structure
- `Scripts\known_paths_registry.json` — Append-only historical registry of Windows AI chat paths using portable environment tokens (`%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`), `era`, `added_at`, `file_filter`, and `exclude_dirs`.
- `Scripts\local_paths.example.json` — Template for optional machine-specific overrides (`Scripts\local_paths.json`, gitignored).
- `Scripts\inspect_ai_apps.ps1` — Read-only discovery scan generating `Data\InspectAI\inspect_report.md` and `Data\InspectAI\detected_paths.json`.
- `Scripts\backup_ai_chats.ps1` — Incremental backup (`robocopy /S /XJ`, without `/MIR` or `/PURGE`) into `Data\BackupChat\`, plus `-PruneNonMatching` (`-DryRun`) and `-DeepBackup`.
- `SansCloud.Chat.Gui\` (`SansCloud.Chat.sln`) — **WPF (.NET 11)** desktop application (`net11.0-windows`) with script runners, `Data\BackupChat\` explorer, file/metadata grid, readable `.jsonl`/`.json`/text viewer, and read-only SQLite inspector (`Microsoft.Data.Sqlite`).
- `Data\BackupChat\` — Incremental chat archive organized by AI system (`README.md` + `sync_log.md` per folder).
- `Data\InspectAI\` — Discovery outputs (`inspect_report.md`, `detected_paths.json`, `README.md`).
- `Data\Logs\` — GUI diagnostic log (`gui_debug.log`).
- `CHANGELOG.md` — Project changelog organized into *Features* and *Bugs*.
- `ROADMAP.md` — Active requests, completed tasks, and future proposals.

## Quick Start (Build & Run)
```powershell
dotnet build SansCloud.Chat.sln --configuration Release
dotnet run --project SansCloud.Chat.Gui\SansCloud.Chat.Gui.csproj
```

## Backup Modes
- **Standard (`ChatsOnly`, default):** Copies only chat transcripts, session files, and chat SQLite databases defined in `Scripts\known_paths_registry.json`.
- **Deep (`-DeepBackup`):** Bypasses `file_filter` and `exclude_dirs` to archive all files in mapped directories for deep analysis of new or evolving AI tools.

## Live Chat Tail Monitoring
To watch an active chat transcript update in real time in PowerShell, use the **Tail** button (or right-click `Copy Tail Command (Live)`) in `SansCloud.Chat.Gui`, which resolves the selected backup item back to its live source path and copies:
```powershell
Get-Content -Path "<live_source_path>" -Wait -Tail 20
```

## License

MIT — see [LICENSE](LICENSE).

---
---

# SansCloud.Chat (Italiano)

Utility per Windows della suite **SansCloud** per individuare, salvare in modo incrementale e consultare le **chat AI locali** (trascrizioni `.jsonl`/`.json` e database SQLite) di assistenti di coding e app AI desktop.

> [!IMPORTANT]
> **Requisiti di sistema — Solo Windows:** utilizza percorsi Windows (`%USERPROFILE%`, `%APPDATA%`, unità `C:\`/`D:\`) e l'utility nativa `robocopy`.

## Modalità di backup
- **Standard (`ChatsOnly`, predefinita):** copia solo trascrizioni delle chat, file di sessione e database SQLite definiti in `Scripts\known_paths_registry.json`.
- **Deep (`-DeepBackup`):** ignora filtri ed esclusioni per archiviare tutti i file nelle cartelle mappate.

## Avvio rapido (Build ed esecuzione)
```powershell
dotnet build SansCloud.Chat.sln --configuration Release
dotnet run --project SansCloud.Chat.Gui\SansCloud.Chat.Gui.csproj
```

## Licenza

MIT — vedi [LICENSE](LICENSE).
