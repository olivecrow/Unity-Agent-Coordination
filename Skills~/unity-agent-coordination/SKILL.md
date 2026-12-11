---
name: unity-agent-coordination
description: Take a FIFO ticket before using or triggering this project's shared Unity Editor, acquire it in order, and return it within the current conversation turn before yielding to the user. Applies to live Editor inspection, import, compilation, tests, Play Mode, builds, serialized edits, and file writes that can trigger import in the open Unity project via Unity CLI, Unity MCP, or other Editor tools. Do not activate for read-only filesystem work, root documentation outside Unity asset folders, planning, or edits in a checkout not open in Unity.
---

# Unity Agent Coordination

Coordinate shared Unity Editor access with one project-local FIFO ticket queue. The `com.olivecrow.unity-agent-coordination` package installs this skill into `.agents/skills/unity-agent-coordination`.

## Scope and pre-check

- **Package missing:** Verify `com.olivecrow.unity-agent-coordination` is still installed in the target project (for example in `Packages/manifest.json` / `Packages/packages-lock.json` or via a successful `status` check). If the package was removed from the project, do not run this ticket workflow; inform the user if an orphaned project-local skill remains.

| Situation | Ticket required? | Action |
| --- | --- | --- |
| Live Editor inspection, import/refresh, compilation, tests, Play Mode, builds, scene/prefab/serialized edits, or writing scripts/assets into the open Unity project | **Yes** | Follow the ticket workflow below before the first such operation |
| Read-only filesystem inspection, planning, editing docs outside Unity asset folders (e.g., root `README.md`), or editing a checkout **not** currently open in Unity | **No** | Work normally without drawing a ticket |
| Target project **is** open in Unity, but no bridge/tool can coordinate tickets with that Editor | **Blocked** | Stop Editor work (and do not write import-triggering files blindly into that project); report attempted routes and errors to the user |

## Package updates

- **Repository Git URL:** `https://github.com/olivecrow/Unity-Agent-Coordination.git`
- **Releases:** `https://github.com/olivecrow/Unity-Agent-Coordination/releases`
- **Best-effort check (once per conversation, non-blocking):** When shell or network access is available, compare the project's installed `com.olivecrow.unity-agent-coordination` version (from `Packages/packages-lock.json`, `Packages/manifest.json`, or the installed package's `package.json`) against the latest `vX.Y.Z` release tag (for example via `git ls-remote --tags --refs https://github.com/olivecrow/Unity-Agent-Coordination.git` or GitHub Releases). If the check fails or the environment is offline/sandboxed, skip it silently and continue normal work.
- **Ask the user — never auto-update:** If a newer version is available, inform the user of the installed vs. latest version along with the Git URL (`https://github.com/olivecrow/Unity-Agent-Coordination.git#v<version>`) or Releases page, and ask whether they want to update. Never pause to ask while holding an `active` or `waiting` ticket (ask before drawing a ticket, or after cleaning up your ticket at the end of the turn), and do not ask repeatedly if the user already declined in this conversation.

## Hard rules

- **One active conversation turn only:** Hold a ticket only within the current active conversation turn. Return it as soon as the current Editor work finishes, and **always** clean up before ending the turn with a final response or suspending work to wait for the user's reply, confirmation, or approval — even when the overall task will continue in the same conversation. Progress messages and tool waits while continuing the current work do not end the turn.
- **`session_id` may persist; tickets must not:** When resuming Editor work in a later turn, enqueue a fresh ticket and wait in FIFO order again. Never reuse a leftover ticket's ownership or queue position from an earlier turn.
- **Always pass `project_path` through project-checked entry points:** Pass the absolute target Unity project folder path as `project_path` on every ticket command via `Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)` or the optional Coplay MCP tool `manage_unity_project_tickets`.
- **Never fall back to legacy unchecked entry points:** Do **not** call the legacy `manage_unity_agent_coordination` tool or `UnityAgentCoordinationCommandRouter.ExecuteJson(string)`. On v0.7.1 and earlier, those entry points ignore `project_path`; when multiple Unity projects are open with mixed package versions, calling them can silently mutate the wrong project's queue.
- **Never bypass the queue or touch internal files:** Never omit `project_path` or metadata fields to work around a stale schema, never silently drop a `notification_token`, never cancel another session's ticket or reset the queue, never launch a second Unity Editor as a workaround, and never read or write `Library/UnityAgentCoordination` directly.
- **No automatic expiry:** Tickets survive compilation/domain reload and never expire automatically. The package cannot detect turn endings or user-input waits; the agent must clean up explicitly. Never use timeouts as permission to bypass ownership. Only the user can manually recover an abandoned queue in `Window > AI Agent Coordination`.

## Choose a bridge and target the right Editor

This package is bridge-agnostic and does not require a built-in MCP server or a specific MCP provider. Use any configured bridge or tool available in your environment that can identify the target Unity Editor, call `ExecuteProjectJson(string)` (or `manage_unity_project_tickets`), and perform the needed Editor operations safely.

- **Unity CLI + Unity Pipeline (preferred when multiple Unity Editors may be open):** Every call is explicitly scoped by `--project-path`. Check connectivity with `unity status --project-path "<Unity-project-path>"`, and execute ticket JSON via `unity command --project-path "<Unity-project-path>" script eval` calling `Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)` and returning `.ToJson()`.
- **Unity MCP servers (Coplay MCP or any other Unity MCP):**
  - The package ships an optional Coplay MCP adapter exposing `manage_unity_project_tickets`.
  - Other Unity MCP servers or custom bridges can forward the same JSON payload to `UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)` (for example via C# evaluation or a custom tool bridge).
  - **Stale MCP schema fallback:** If a stale schema rejects `project_path`, any metadata field, or `notification_token`, call the custom-tool dispatcher (for Coplay, `execute_custom_tool` with `tool_name: "manage_unity_project_tickets"` and a `parameters` object — which still runs `ExecuteProjectJson` and fails closed with `project_mismatch` if routed to another Editor), switch to Unity CLI `--project-path`, or reconnect to refresh tool discovery.
- **Targeting open Editors with available environment tools:**
  - Bind or verify the target Editor on **every** Editor operation (reads, saves, edits, cleanup) using Unity CLI `--project-path`, a per-call instance selector, a dedicated connection, or available environment/desktop inspection tools (such as process/window inspection or computer use) to confirm which open Unity Editor corresponds to the target project and interact with it reliably.
  - Avoid relying on a shared `set_active_instance` followed by separate operations when another open Editor could switch the active target between calls.
- **Failover and mixed-version Editors:**
  - If one bridge fails, returns `project_mismatch`, or hits another open Editor running v0.7.1 or earlier (where `ExecuteProjectJson` / `manage_unity_project_tickets` is unavailable), switch to another available bridge or targeting method for the intended Editor before reporting a blocker. Keep your `session_id` and any issued `ticket_id` when switching.
  - If the **intended target project itself** only has v0.7.1 or earlier installed, stop and ask the user whether to upgrade `com.olivecrow.unity-agent-coordination` (`https://github.com/olivecrow/Unity-Agent-Coordination.git`) rather than falling back to legacy unchecked entry points.
  - If a response is lost or ambiguous, reconcile with `status` (verifying `project_path`) before retrying.
  - Only if **no** available bridge or environment tool can safely identify, coordinate tickets with, and access the target Editor, report the attempted routes and errors and stop Editor work.

## Required session metadata (before every `enqueue`)

Look up all four fields before every `enqueue`:

- `program`: host program running this session
- `model`: actual running model
- `reasoning_effort`: selected reasoning level/effort
- `session_name`: actual conversation title

Rules:
- Check your runtime/session context and official host-provided metadata lookup tools or skills (even when a value is absent from the prompt). Do not scan arbitrary user profile files outside sanctioned host tools.
- Send verified host-reported values. Never guess, send blanks, or substitute a task label or `session_id` for `session_name`.
- Use the literal string `Unknown` **only** after checking available host sources and confirming the value cannot be verified.
- Do not call `enqueue` until lookup is complete and all four fields are populated.

## Ticket workflow

Follow these steps in order:

### 1. Verify bridge, target project, and leftover tickets
- Send `status` with the absolute `project_path` through `ExecuteProjectJson` or `manage_unity_project_tickets`.
- Confirm `success: true` and that the echoed `project_path` matches your target project (Windows paths are canonically normalized for slashes, case, and aliases; `success: true` confirms canonical equality).
- Choose or reuse a **collision-resistant unique `session_id`** for this task/conversation (for example, your host session/conversation ID or a fresh UUID — never a generic constant like `task-a`). Retain it throughout the lifecycle.
- Inspect `queue.tickets` for any leftover ticket belonging to your `session_id` from an earlier turn. If one exists, clean it up (`release` or `cancel` if `active`, `cancel` if `waiting`) and verify it is absent from `queue.tickets` before proceeding.

### 2. Look up session metadata
- Complete the four-field lookup (`program`, `model`, `reasoning_effort`, `session_name`) and prepare a short task `label` (recommended; optional in the API), written in the same language you are using to converse with the user.

### 3. (Optional) Start the local turn-notification watcher
- **Skip directly to Step 4 (and poll `status` in Step 5)** unless your environment provides **both** PowerShell 7 (`pwsh`) **and** a background/persistent shell session that lets you read the first stdout line while keeping the process running. Never run this script synchronously, or it will block until timeout before `enqueue`.
- Start as a persistent/background session (use `pwsh` even on Windows; if `pwsh` is unavailable or script execution is blocked, fall back to `status` polling without changing execution policy):
  ```powershell
  pwsh -NoProfile -File "<Unity-project-path>/.agents/skills/unity-agent-coordination/scripts/wait_for_turn.ps1" -ProjectPath "<Unity-project-path>" -Timeout 120
  ```
- Read the first JSON line (`{"event":"ready","notification_token":"<32-hex>"}`) and save `notification_token` for Step 4.

### 4. Enqueue and verify returned ticket
- Call `enqueue` with `project_path`, `session_id`, `label` (written in the user's conversation language), all four metadata fields, and (if Step 3 ran) `notification_token`.
- Save `ticket.ticket_id`. Verify that the returned `project_path` matches your target project and that `ticket` contains all four submitted metadata values before calling `acquire`.
- **If metadata differs** (for example, a stale bridge dropped fields or an uncleaned leftover ticket existed for `session_id`): reconcile with `status`, clean up your incorrect ticket if still outstanding, fix the request or bridge (an `enqueue` retry preserves the original ticket's metadata), and draw one replacement. If the replacement still differs, clean up, report the problem, and stop before using the Editor.
- If `queue.next_ticket_id` already equals your `ticket.ticket_id`, stop the optional watcher (if running) and proceed immediately to `acquire` in Step 5.

### 5. Wait for your turn and `acquire`
- **Use waiting time productively (do not sit idle):** Whether you are waiting on the watcher or polling `status`, do not waste time idling if useful independent work is available. Read source files and assets, analyze dependencies, design and plan your exact edits, edit non-Unity documentation, or run unrelated read-only checks while waiting — so that once `acquire` succeeds you can finish Editor work quickly and return the ticket promptly. **Never** use or trigger the live Editor or write scripts/assets into the open Unity project before `acquire` succeeds.
- **With watcher:** Keep the watcher running in the background while doing independent work until it prints `{"event":"turn","ticket_id":"..."}` (or exits/times out). On `turn`, timeout, watcher exit, connection loss, or domain reload, reconcile with `status`. **Do not cancel your waiting ticket solely because the watcher timed out** — canceling loses your FIFO position; fall back to `status` polling with backoff instead. (If you explicitly need a replacement watcher token, cancel the waiting ticket first because `enqueue` retries preserve the original token.) Notifications are best-effort hints, not ownership, and cannot wake a finished agent turn.
- **Without watcher (or after fallback):** Poll `status` with backoff (for example 5s → 10s → up to 30s) between independent work batches.
- Call `acquire` (`project_path`, `session_id`, `ticket_id`) **only when** `queue.next_ticket_id` equals your `ticket_id`.
- Do not use or trigger the Editor until `acquire` returns `success: true`.
- `not_your_turn` and `editor_busy` preserve your queue place while you remain in this turn. If the active ticket remains unchanged for an extended period or you must yield for user input, `cancel` your waiting ticket before yielding and report the blocked queue to the user.

### 6. Work safely while owning the active ticket
- **Pre-work save:** Immediately after `acquire` succeeds and before starting the requested work, perform a full Unity Editor save (`File > Save`, plus saving pending changes in open editor windows that have their own save commands such as Shader Graph) using the simplest method available in your environment. Verify the save succeeded before making changes. *(In Play Mode, Unity does not allow scene saving — skip scene save rather than exiting Play Mode unless the task requires it.)* The package does not perform saves for you.
- **Re-verify ownership before each batch:** Immediately before each batch of Editor operations or import-triggering writes, check `status` and confirm `queue.active_ticket_id` still equals your `ticket_id`. **If it no longer matches** (for example, the user canceled the ticket in the Editor window), stop Editor operations immediately and report to the user instead of continuing.
- Bind or verify the target Editor on every Editor operation (reads, saves, edits, cleanup).

### 7. Clean up and verify removal (mandatory `finally`)
Always execute cleanup on success, failure, abandonment, and before ending the turn or suspending work for user reply, confirmation, or approval:

1. Finish or safely stop any Editor operations you started.
2. **If your ticket is `active`:** While you still own it, repeat the full Editor save (`File > Save` and open window saves such as Shader Graph) using the simplest available method. If a save fails, record the affected item and error for the user and **still release the ticket**. Then call `release` (`project_path`, `session_id`, `ticket_id`).
3. **If your ticket is still `waiting`:** Call `cancel` (`project_path`, `session_id`, `ticket_id`). Never `acquire` a waiting ticket just to return it.
4. Stop any running watcher process.
5. **Verify removal:** Confirm `success: true`, `project_path` matches your target project, and your `ticket_id` is absent from `queue.tickets`.
6. **Reconcile uncertainty:** If the cleanup response is missing, failed, ambiguous, or returns `project_mismatch` or `ticket_not_found`, verify `project_path` and reconcile with `status` against the target Editor before retrying cleanup of your own ticket.
7. **Report unresolved cleanup:** If cleanup remains impossible or unconfirmed, stop Editor use and report `session_id`, `ticket_id`, and the cleanup error to the user. Never claim the ticket was returned or the queue is free without confirmation.

Read [references/mcp-protocol.md](references/mcp-protocol.md) for the command table, request/response JSON schemas, Unity CLI and MCP call examples, complete `error_code` handling, and watcher output specification.
