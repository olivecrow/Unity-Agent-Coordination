# Editor Ticket Protocol

Each command executes inside the target Unity Editor and operates on that project folder's FIFO queue. No prior work registration, revision value, role, file scope, VCS metadata, or external executable is required.

## Core lifetime and safety rules

- **Single active conversation turn:** Hold a ticket only within the current active conversation turn. Return it when the current Editor work finishes, and always clean up before ending the turn with a final response or suspending work for user reply, confirmation, or approval — even if the task continues in the same conversation. Progress messages and tool waits during active work do not end the turn.
- **`session_id` vs. ticket lifetime:** Generate a collision-resistant unique `session_id` (e.g., host session/conversation ID or UUID — never a shared literal like `task-a`). A `session_id` may persist across turns, but a ticket must not. Clean up and verify removal of any leftover ticket from an earlier turn before enqueueing a fresh ticket.
- **Use waiting time productively:** While waiting for your turn (whether via the notification watcher or `status` polling), do not sit idle if useful independent work exists — read files, inspect code/assets, plan exact edits, or do non-Unity-affecting work so you can complete Editor operations quickly once acquired. Never use or trigger the live Editor or write import-triggering files into the open Unity project before `acquire` succeeds.
- **Cleanup and verification:** Before yielding, finish or safely stop Editor operations you started, perform a full Editor save (`File > Save` and open window saves such as Shader Graph) using the simplest available method while still owning an active ticket (skipping scene save in Play Mode), then `release` an `active` ticket or `cancel` a `waiting` ticket (never `acquire` a waiting ticket just to return it). Confirm `success: true`, matching `project_path`, and absence of your `ticket_id` from `queue.tickets`. Reconcile missing/ambiguous responses with `status` before retrying cleanup; if cleanup stays unconfirmed, stop Editor use and report `session_id`, `ticket_id`, and the error without claiming release.
- **No automatic turn detection or expiry:** The package cannot detect turn endings or user-input waits, and tickets do not expire automatically. One session can hold at most one outstanding ticket; retrying `enqueue` returns that existing ticket with its original metadata and `notification_token`. At most one ticket is active at a time. Ticket `number` values are allocated under a cross-process mutex and determine FIFO order even when timestamps match.

## Commands

Every command must pass `project_path` as the absolute path to the target Unity project folder. The router normalizes `project_path` (including Windows slashes, casing, 8.3 aliases, and symlinks) and rejects mismatches (`project_mismatch`) or invalid/relative paths (`invalid_project_path`) before modifying any queue.

| Action | API-required inputs | Additional inputs | Behavior |
| --- | --- | --- | --- |
| `status` | `project_path` | — | Return current normalized `project_path` and `queue` snapshot |
| `enqueue` | `project_path`, `session_id` | **Agent-required:** `program`, `model`, `reasoning_effort`, `session_name`<br>**Recommended:** `label` (in the user's conversation language)<br>**Optional:** `notification_token` (32-hex) | Issue a new `waiting` ticket (or return the session's existing outstanding ticket unchanged) |
| `acquire` | `project_path`, `session_id`, `ticket_id` | — | Transition your ticket to `active` when `queue.next_ticket_id == ticket_id` and the Editor is ready |
| `release` | `project_path`, `session_id`, `ticket_id` | — | Remove your `active` ticket (`ticket.state: "released"`) and notify the next ticket |
| `cancel` | `project_path`, `session_id`, `ticket_id` | — | Remove your `waiting` or `active` ticket (`ticket.state: "canceled"`) and notify the next ticket |

### Session metadata on `enqueue`

Before each `enqueue`, check your runtime/session context and official host-provided metadata lookup tools/skills (do not probe arbitrary local profile files) to verify `program`, `model`, `reasoning_effort`, and `session_name`. Send all four fields, using literal `Unknown` only for values that remain unverifiable after checking. Verify all four returned fields in `ticket` before calling `acquire`. Write the short task `label` in the same language you are using to converse with the user. For backward compatibility with older clients, the API still accepts omitted metadata fields and displays them as `Unknown` in the Editor window.

## JSON request and response examples

### Requests

```json
{"action":"status","project_path":"/abs/path/to/unity-project"}
```

```json
{
  "action": "enqueue",
  "project_path": "/abs/path/to/unity-project",
  "session_id": "session-7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "label": "Inspect lobby scene",
  "program": "Example Agent",
  "model": "Example Model",
  "reasoning_effort": "high",
  "session_name": "Lobby scene review",
  "notification_token": "0123456789abcdef0123456789abcdef"
}
```

```json
{"action":"acquire","project_path":"/abs/path/to/unity-project","session_id":"session-7c9e6679-7425-40de-944b-e07fc1f90ae7","ticket_id":"<returned-id>"}
```

```json
{"action":"release","project_path":"/abs/path/to/unity-project","session_id":"session-7c9e6679-7425-40de-944b-e07fc1f90ae7","ticket_id":"<returned-id>"}
```

```json
{"action":"cancel","project_path":"/abs/path/to/unity-project","session_id":"session-7c9e6679-7425-40de-944b-e07fc1f90ae7","ticket_id":"<returned-id>"}
```

### Success response shape

```json
{
  "success": true,
  "message": "OK",
  "project_path": "/abs/path/to/unity-project",
  "ticket": {
    "ticket_id": "3f9a1b2c4d5e6f708192a3b4c5d6e7f8",
    "number": 1,
    "session_id": "session-7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "label": "Inspect lobby scene",
    "program": "Example Agent",
    "model": "Example Model",
    "reasoning_effort": "high",
    "session_name": "Lobby scene review",
    "notification_token": "0123456789abcdef0123456789abcdef",
    "state": "waiting",
    "issued_utc": "/Date(1760832000000)/"
  },
  "queue": {
    "tickets": [
      {
        "ticket_id": "3f9a1b2c4d5e6f708192a3b4c5d6e7f8",
        "number": 1,
        "session_id": "session-7c9e6679-7425-40de-944b-e07fc1f90ae7",
        "label": "Inspect lobby scene",
        "program": "Example Agent",
        "model": "Example Model",
        "reasoning_effort": "high",
        "session_name": "Lobby scene review",
        "notification_token": "0123456789abcdef0123456789abcdef",
        "state": "waiting",
        "issued_utc": "/Date(1760832000000)/"
      }
    ],
    "next_ticket_id": "3f9a1b2c4d5e6f708192a3b4c5d6e7f8"
  }
}
```

### Error response shape

```json
{
  "success": false,
  "error_code": "project_mismatch",
  "message": "Target project mismatch: requested '/abs/path/to/project-a', but this Editor is '/abs/path/to/project-b'.",
  "project_path": "/abs/path/to/project-b"
}
```

### Omitted-field rules (`EmitDefaultValue = false`)

- Every response (success and failure) echoes the responding Editor's normalized `project_path`.
- On **error** (`success: false`), `queue` and `ticket` are omitted and `error_code` is present.
- On **`status`**, `ticket` is omitted.
- `queue.active_ticket_id` is omitted when no ticket is active.
- `queue.next_ticket_id` is omitted whenever an active ticket exists or the queue is empty.
- `ticket.notification_token` is omitted when not registered.
- On `release` and `cancel`, `ticket.state` is `"released"` or `"canceled"` and the ticket is already absent from `queue.tickets`.

## Error codes and agent actions

| `error_code` | Meaning | Required agent action |
| --- | --- | --- |
| `project_mismatch` | Another open Unity Editor answered; queue was untouched | Check echoed `project_path` and re-target the intended Editor (e.g., Unity CLI `--project-path`, another MCP/bridge, or environment/window inspection) |
| `invalid_project_path` | `project_path` is relative, blank, or invalid on this OS | Pass a valid absolute path to the target Unity project folder |
| `missing_parameter` | Required `action`, `project_path`, `session_id`, or `ticket_id` missing | Fix the request parameters and retry |
| `parameters_required` / `invalid_json` / `unknown_action` | Malformed command JSON or invalid `action` | Fix JSON serialization or use `status`, `enqueue`, `acquire`, `release`, or `cancel` |
| `not_your_turn` | An earlier ticket is ahead in FIFO order (queue place preserved) | Keep waiting during this turn; `cancel` before yielding to the user |
| `editor_busy` | Another ticket is `active`, OR Editor is compiling, importing, building, or transitioning Play Mode (queue place preserved) | Keep waiting during this turn and retry after `status` shows your ticket is next and Editor is ready; `cancel` before yielding |
| `ticket_not_active` | Called `release` on a `waiting` ticket | Call `cancel` instead of `release` |
| `ticket_not_found` | Ticket is no longer in the queue (already cleaned up or canceled by operator) | Reconcile with `status`; stop Editor operations if your active ticket disappeared externally |
| `not_ticket_owner` | `session_id` does not match the ticket's owner | Never manipulate another session's ticket; verify your `session_id` and `ticket_id` via `status` |
| `invalid_notification` | `notification_token` is not 32 hex characters | Regenerate via `wait_for_turn.ps1` or omit and use `status` polling |
| `notification_in_use` | Token is already registered by another ticket | Start a fresh watcher (new GUID token) or fall back to `status` polling |
| `queue_busy` | Cross-process storage mutex timed out (15s) | Transient contention — retry with backoff and reconcile with `status` |
| `state_corrupt` | `tickets.json` is unreadable or failed invariant checks (fail-closed) | Do **not** retry mutations or edit queue files; stop and ask the user to inspect/reset via `Window > AI Agent Coordination` |
| `storage_error` | Filesystem I/O or permission error accessing `Library/UnityAgentCoordination` | Stop Editor work and report the error to the user |
| `queue_full` | Ticket sequence counter exhausted | Stop and report to the user (requires operator queue reset) |

## Bridge and transport entry points

This protocol is bridge-agnostic and does not require built-in MCP or a specific MCP provider. Forward JSON commands to `Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)` inside the target Editor and return `.ToJson()`.

### Unity CLI + Unity Pipeline (recommended when multiple Editors are open)

Every call is explicitly scoped with `--project-path`:

```bash
unity status --project-path "<Unity-project-path>"
```

Pass the following C# body to `unity command --project-path "<Unity-project-path>" script eval` (populate the relevant fields for `enqueue`, `acquire`, `release`, or `cancel`):

```csharp
var command = new Olivecrow.UnityAgentCoordination.CoordinationCommand
{
    Action = "status",
    ProjectPath = @"<Unity-project-path>"
};
string json = Olivecrow.UnityAgentCoordination.QueueJson.Serialize(command);
return Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter
    .ExecuteProjectJson(json).ToJson();
```

### Unity MCP servers (Coplay MCP and other Unity MCP bridges)

- **Coplay MCP (optional bundled adapter):** Call `manage_unity_project_tickets` with `project_path` and the command fields.
- **Stale Coplay MCP schema fallback:** If tool discovery rejects `project_path`, metadata fields, or `notification_token`, call `execute_custom_tool` (still project-checked by `ExecuteProjectJson`), switch to Unity CLI `--project-path`, or reconnect:
  ```json
  {
    "tool_name": "manage_unity_project_tickets",
    "parameters": {
      "action": "status",
      "project_path": "/abs/path/to/unity-project"
    }
  }
  ```
- **Other Unity MCP servers or custom bridges:** Invoke `Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)` via the bridge's C# evaluation or custom command runner and return `.ToJson()`.

### Forbidden legacy fallbacks (v0.7.1 and earlier)

Do **not** fall back to the legacy Coplay tool `manage_unity_agent_coordination` or `UnityAgentCoordinationCommandRouter.ExecuteJson(string)`. When multiple Unity projects are open with mixed package versions, an Editor running v0.7.1 or earlier ignores `project_path` on those legacy entry points and silently mutates the wrong project's queue. In current builds, all public mutation paths enforce `project_path`, and `ExecuteProjectJson` / `manage_unity_project_tickets` fail closed at method/tool lookup time against older Editors. If the intended target project itself runs v0.7.1 or earlier, ask the user to upgrade the package.

### Targeting open Editors on every Editor operation

For every Editor operation (reads, saves, edits, cleanup), bind or verify the target Editor using Unity CLI `--project-path`, a per-call instance selector, a dedicated connection, or available environment/desktop inspection tools (such as process/window inspection or computer use) to identify the right open project reliably. Avoid relying on a shared `set_active_instance` call followed by separate operations when another Editor may switch targets between calls.

## Optional local notification watcher (`wait_for_turn.ps1`)

Only use the watcher if your environment has **both** PowerShell 7 (`pwsh`) **and** a background/persistent shell session that lets you read the first stdout line while keeping the process running. Never execute it synchronously.

```powershell
pwsh -NoProfile -File "<Unity-project-path>/.agents/skills/unity-agent-coordination/scripts/wait_for_turn.ps1" -ProjectPath "<Unity-project-path>" -Timeout 120
```

- Use `pwsh` even on Windows; if unavailable or blocked, fall back to `status` polling without changing execution policy.
- Requires read access to `<Unity-project-path>/Library`.
- If `enqueue` already shows `queue.next_ticket_id == ticket.ticket_id`, stop the watcher and `acquire` immediately.
- **Do not cancel a waiting ticket solely because the watcher timed out** — canceling loses your FIFO spot. Reconcile with `status` and continue with `status` polling (only cancel first if you intentionally want to re-enqueue with a replacement token, since `enqueue` retries preserve the original token).
- Notifications are best-effort hints, not ownership, and cannot restart an agent whose turn has ended.

| Watcher stdout JSON | Exit code | Meaning / Next step |
| --- | --- | --- |
| `{"event":"ready","notification_token":"<32-hex>"}` | *(running)* | Pass `notification_token` in `enqueue`; keep process alive while waiting |
| `{"event":"turn","ticket_id":"<id>"}` | `0` | Queue may be ready for you — call `status`, verify `next_ticket_id`, then `acquire` |
| `{"event":"timeout"}` | `2` | Timeout reached — reconcile with `status` and switch to polling with backoff (keep ticket) |
| Error / unexpected exit | non-zero (e.g. `1`) | Watcher stopped — reconcile with `status` and fall back to polling with backoff |

## Readiness, persistence, and operator recovery

- **Editor readiness:** The Unity router refuses a **new** `acquire` (`editor_busy`) while compiling, importing/updating assets, building a player, or transitioning Play Mode. Stable Play Mode is allowed. Failed acquisition never removes or reorders a ticket. During the same turn, the owning session can safely retry `acquire` on its already-active ticket.
- **Domain reload:** Queue state persists in `Library/UnityAgentCoordination/tickets.json` across compilation and domain reloads; an active ticket is never automatically released during compilation. Never read or write files inside `Library/UnityAgentCoordination` directly.
- **Operator recovery (outside the AI protocol):** If a session disappears, its ticket remains in place. In `Window > AI Agent Coordination`, the user can remove one ticket with **Cancel Ticket** (after confirming an active ticket's session has stopped using the Editor) or clear the queue with **Reset Abandoned Queue**. Corrupt queue files fail closed instead of discarding ownership; a confirmed operator reset backs up unreadable queue contents to a unique `*.corrupt` file beside `tickets.json`.

## Package source and update checks

- **Git URL:** `https://github.com/olivecrow/Unity-Agent-Coordination.git` (UPM tag form: `https://github.com/olivecrow/Unity-Agent-Coordination.git#v<version>`)
- **Releases:** `https://github.com/olivecrow/Unity-Agent-Coordination/releases`
- **Update prompt (best-effort, non-blocking):** Once per conversation when network/git access is available, agents may compare the installed `com.olivecrow.unity-agent-coordination` version against the latest `vX.Y.Z` tag (e.g., via `git ls-remote --tags --refs https://github.com/olivecrow/Unity-Agent-Coordination.git`). If a newer version exists, tell the user both versions and ask whether they want to update — never auto-update, never block work if the check fails, and never pause to ask while holding an `active` or `waiting` ticket.
