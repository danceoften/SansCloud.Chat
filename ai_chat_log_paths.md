# Local AI Chat & Log Paths

Standard Windows paths (using `%USERPROFILE%` and `%APPDATA%` environment tokens).

## 1. Antigravity Desktop
- **Main conversations directory (`brain`):** `%USERPROFILE%\.gemini\antigravity\brain`
- **Per-chat transcript structure:** `<conversation-id>\.system_generated\logs\transcript.jsonl` and `transcript_full.jsonl`

---

## 2. OpenCode
- **Main data directory & SQLite database (`opencode.db`):** `%USERPROFILE%\.local\share\opencode`
- **Logs directory:** `%USERPROFILE%\.local\share\opencode\log`

---

## 3. Qwen Code (`qwenlm.qwen-code-vscode-ide-companion`)
- **VS Code extension conversations (`globalStorage`):** `%APPDATA%\Code\User\globalStorage\qwenlm.qwen-code-vscode-ide-companion\conversations`
- **Main Qwen Code directory:** `%USERPROFILE%\.qwen`
  - **Sessions:** `%USERPROFILE%\.qwen\sessions`
  - **Projects:** `%USERPROFILE%\.qwen\projects`
  - **Debug logs:** `%USERPROFILE%\.qwen\debug`
  - **File history:** `%USERPROFILE%\.qwen\file-history`

---

## 4. Amazon Q
- **Chat history:** `%USERPROFILE%\.aws\amazonq\history`
- **Main directory & LSP logs (`lspLog.log`):** `%USERPROFILE%\.aws\amazonq`
- **VS Code extension data (`globalStorage`):** `%APPDATA%\Code\User\globalStorage\amazonwebservices.amazon-q-vscode`

---

## 5. Gemini Code Assist & Gemini CLI
- **Local VS Code extension data (`globalStorage`):** `%APPDATA%\Code\User\globalStorage\google.geminicodeassist` (primary chats live in VS Code `state.vscdb`)
- **Gemini CLI chats & project map:** `%USERPROFILE%\.gemini\tmp\*\chats\session-*.json(l)` and `%USERPROFILE%\.gemini\projects.json`
- **Shared `.gemini` logs:** `%USERPROFILE%\.gemini\logs`
