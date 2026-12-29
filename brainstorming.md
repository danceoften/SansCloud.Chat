# Brainstorming & Architectural Notes — SansCloud.Chat

Working space for open technical investigations and future architectural ideas (kept separate from `ROADMAP.md`, which tracks active requests and bugs).

*(Official project name decided: **`SansCloud.Chat`** under the **`SansCloud`** suite.)*

---

## 1. Dedicated Viewers by Item Type (2026-12-28)
- Depending on the node/file selected in `BackupChat Explorer` and the center grid, the right-hand detail pane should evolve into specialized viewers:
  - **Transcript Viewer** for `.jsonl` / `.json` conversations (chat bubble / role-colored layout with timestamps and voice-transcription markers).
  - **Markdown / Document Viewer** for `.md` artifacts, `README.md`, and `sync_log.md`.
  - **SQLite Chat & State Viewer** for `state.vscdb` and `opencode.db` (table browser + dedicated presets to extract AI extension chat threads cleanly).
