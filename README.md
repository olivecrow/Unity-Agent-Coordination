# Unity Agent Coordination

[English](README.md) | [한국어](README.ko.md)

A FIFO ticket queue for AI access to one Unity Editor: draw a ticket, wait for your turn, use the Editor, and return the ticket. Each Unity project has its own queue.

## Requirements and installation

The Core and Editor assemblies use Unity, built-in .NET APIs and Windows directory APIs for project identification on Windows. There are no required UPM dependencies, external executables, version-control metadata, or separate work-registration steps. Git, Unity Version Control, and projects without version control use the same ticket flow.

Install from a Git URL in Unity Package Manager (`Packages/manifest.json`), install a release `.tgz` from [GitHub Releases](https://github.com/olivecrow/Unity-Agent-Coordination/releases), or copy this folder to `Packages/com.olivecrow.unity-agent-coordination`:

```json
"com.olivecrow.unity-agent-coordination": "https://github.com/olivecrow/Unity-Agent-Coordination.git#v0.8.0"
```

Or as a local embedded package:

```json
"com.olivecrow.unity-agent-coordination": "file:com.olivecrow.unity-agent-coordination"
```

After import and compilation, the package registers its project-local agent skill in that project's `.agents/skills/unity-agent-coordination`. It preserves user changes, updates unchanged package-owned files, and cleans them up during normal Package Manager removal. See [Agent Setup](Documentation~/agent-setup.md).

## Use

**Tickets are scoped to one active conversation turn.** Return them as soon as the current Editor work finishes, and always before ending the turn with a final response or suspending work to wait for the user's reply, confirmation, or approval, even if the task will continue in the same conversation. Progress messages and tool waits while continuing the current work do not end the turn. The `session_id` may persist across turns; a ticket must not.

1. Choose a collision-resistant unique `session_id` for this AI task (for example, your host session/conversation ID or a fresh UUID). Before calling `enqueue`, look up and include all four fields: `program`, `model`, `reasoning_effort`, and `session_name` from runtime/session context and official host lookup tools, using `Unknown` only when a value cannot be verified. Verify the recorded values before acquiring the returned `ticket_id`. Retrying `enqueue` for that session returns its outstanding ticket with its original metadata.
2. Wait until `queue.next_ticket_id` matches your ticket. Do not sit idle while waiting — perform useful independent read-only or non-Unity-affecting work (reading code/assets, planning edits) without touching the Editor or writing import-triggering files into the open project. Optionally start the PowerShell 7 watcher before enqueue when a background/persistent shell session is available; see the [protocol](Documentation~/mcp-protocol.md). Reconcile with `status` after a notification or timeout (do not cancel a waiting ticket solely because the watcher timed out).
3. Call `acquire` with your session and ticket. Use the Editor only after success; an active ticket blocks every other ticket. Run a full Editor save (`File > Save` and open window saves such as Shader Graph, skipping scene save in Play Mode) using the simplest available method before starting work and before releasing.
4. In cleanup/finally, finish or safely stop Editor operations you started, then `release` your active ticket or `cancel` your waiting ticket, including on failure and before ending the turn or waiting for user input. The next waiting session may then acquire its ticket.
5. Verify cleanup success and that your ticket is absent from the returned `queue.tickets`. If the response is missing, failed, or ambiguous, use `status` to reconcile before retrying cleanup. Report unresolved cleanup with your session/ticket IDs and error; do not claim release without confirmation.
6. When resuming Editor work, enqueue a fresh ticket and wait in FIFO order again, even in the same conversation. Clean up and verify removal of any ticket you left from an earlier turn before enqueueing again.

Use `cancel` to abandon your own waiting or active ticket. No session can acquire, release, or cancel another session's ticket. Tickets do not expire automatically. In `Window > AI Agent Coordination`, the user can choose **Cancel Ticket** on a single ticket or **Reset Abandoned Queue** to clear the queue. Before canceling any active ticket, confirm that its session has stopped using the Editor.

The package coordinates cooperating agents; it cannot detect conversation turn endings or user-input waits, so agents must explicitly clean up their tickets. It does not intercept unrelated bridge commands or automatically run saves, compilation, tests, builds, or version-control operations. Queue state survives compilation/domain reloads in `Library/UnityAgentCoordination/tickets.json` and is protected by a cross-process mutex and atomic file replacement. Returned tickets are removed; the stored counter remains small.

## AI transport

The package is bridge-agnostic and does not require a built-in MCP server or a specific MCP provider. The public C#/JSON entry point is `UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)`. Use any available bridge or environment tool that can identify and reach the target Editor — such as Unity CLI with Unity Pipeline, Coplay MCP, or any other Unity MCP server or custom bridge. If one route fails, try another configured route or targeting method for that Editor. See [agent and bridge setup](Documentation~/agent-setup.md).

An optional Coplay adapter exposes `manage_unity_project_tickets` and `get_unity_agent_coordination`. It compiles only when Coplay `10.1.2` through `10.x` is already installed. The adapter uses Coplay's existing JSON dependency; the Core and Editor assemblies do not depend on it. Every project-checked call requires `project_path` (absolute target Unity project path) and every router response echoes `project_path`, so shared multi-Editor sessions fail closed with `project_mismatch` instead of modifying another Editor's queue. Do not fall back to the legacy v0.7.1 tool `manage_unity_agent_coordination` or `ExecuteJson(string)` — in multi-Editor setups with mixed package versions, v0.7.1 and earlier ignore `project_path` and can silently mutate the wrong project's queue. If the intended target project itself runs v0.7.1 or earlier, upgrade the package.

See the five-command [protocol](Documentation~/mcp-protocol.md). Optional NUnit tests under `Tests` require a test environment; that framework is not installed as a runtime package dependency.

## Upgrading and validation

The 0.5 protocol replaces the old work-registration, claims, integrator, and commit-validation APIs. Stop existing sessions and return their tickets before upgrading. Previous coordination state is not imported into the new project-local queue.

The ticket lifecycle is covered by standalone tests. The optional watcher requires PowerShell 7 and a background/persistent shell session; polling remains available. Live notification handoffs were checked in Unity `6000.6.8f1` with Codex and Antigravity. Other Unity versions and platforms have not been qualified for notification handoffs; standalone tests do not substitute for Unity Test Runner checks.

## License

MIT. See [LICENSE.md](LICENSE.md).
