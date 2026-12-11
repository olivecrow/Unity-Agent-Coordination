# Agent Setup

[English](agent-setup.md) | [한국어](agent-setup.ko.md)

## Project-local agent skill

After package import and compilation, Editor initialization copies `Skills~/unity-agent-coordination` to the Unity project's `.agents/skills/unity-agent-coordination`. No user-global skill or automatic `AGENTS.md` edit is needed. The installer updates unchanged managed files and preserves unmanaged/user-modified skills with a warning. Normal Package Manager removal cleans up unchanged package-owned files. Removal while Unity is closed may leave the project-local copy; its instructions do not run the ticket workflow if the package is absent.

Remove a previous global copy only after confirming the project-local skill exists. Review and commit or ignore generated project-local files according to the project's normal workflow. This administrative choice does not affect ticket ownership.

After updating, verify that the generated skill names `manage_unity_project_tickets` and `ExecuteProjectJson`, forbids falling back to legacy v0.7.1 entry points, and covers Editor targeting, full Editor saves (`File > Save`), single-turn ticket cleanup, and best-effort update checks against `https://github.com/olivecrow/Unity-Agent-Coordination.git` (asking the user before updating). Merge these instructions if local customizations prevented an update.

## Choose an available Unity bridge

This package is bridge-agnostic and does not require a built-in MCP server or a specific MCP provider. Use any configured bridge or environment tool that can identify the target Unity Editor, call `UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)` (or the optional Coplay MCP tool `manage_unity_project_tickets`) inside that Editor, and operate on it safely. Always pass `project_path` (the absolute target Unity project path) and confirm that the returned `project_path` in `status` and subsequent responses matches your target project. If one route fails or returns `project_mismatch`, switch to another configured project-scoped route or targeting tool for that Editor. Keep your `session_id` and `ticket_id` when switching, and use `status` to reconcile a missing or ambiguous response before retrying a ticket command.

- **Unity CLI with Unity Pipeline** *(preferred when multiple Unity Editors may be open because `--project-path` scopes every call)*. Check connectivity with `unity status --project-path "<Unity-project-path>"`. Pass the following C# body to `unity command --project-path "<Unity-project-path>" script eval` to read the queue.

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

- **Unity MCP servers (Coplay MCP and other Unity MCP bridges)**. The package ships an optional Coplay MCP adapter exposing `manage_unity_project_tickets`; call it with the absolute target `project_path` and verify the echoed directory (or use `execute_custom_tool` if a stale schema rejects newer parameters). Other Unity MCP servers or custom bridges can forward the same JSON command to `UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)` via C# evaluation or custom tool execution.
- **Never fall back to legacy v0.7.1 entry points.** Do not call `manage_unity_agent_coordination` or `UnityAgentCoordinationCommandRouter.ExecuteJson(string)`. When multiple Unity projects are open with mixed package versions, Editors running v0.7.1 or earlier ignore `project_path` on those legacy entry points and can silently mutate the wrong project's queue. If the intended target project itself runs v0.7.1 or earlier, upgrade its package instead.

For every Editor operation (reads, saves, edits, and cleanup), bind or verify the target Editor using Unity CLI `--project-path`, a per-call instance selector, a dedicated connection, or available environment/desktop inspection tools (such as process/window inspection or computer use) to confirm which open Editor corresponds to the target project. Avoid relying on a shared `set_active_instance` call followed by separate operations when another Editor may switch targets between calls. Only if no available bridge or environment tool can safely identify, coordinate tickets with, and access the target Editor should the agent stop Editor work and report the issue to the user.

For agents that do not load `.agents/skills/`, link [the protocol](mcp-protocol.md) from the project's instructions: enqueue with a collision-resistant unique `session_id`, wait for your ticket, acquire, perform a full Editor save (`File > Save` and open window saves such as Shader Graph, skipping scene save in Play Mode) using the simplest available method before starting work and before releasing, and use the Editor only within the current active conversation turn. In finally/cleanup, finish or safely stop operations you started, release an active ticket or cancel a waiting ticket, and verify removal before ending the turn or suspending work for user reply, confirmation, or approval. This applies on failure and even if the task will continue in the same conversation; keep the `session_id` if useful, but enqueue a fresh ticket when resuming. Reconcile uncertain cleanup with `status` and report unresolved cleanup without claiming release. Every participant must honor this protocol; other bridge commands are not intercepted, and the package cannot detect turn endings or user-input waits.

Before enqueueing, agents must look up and send `program`, `model`, `reasoning_effort`, and `session_name`. Check the available runtime/session context and official host-provided lookup tools or skills (do not scan arbitrary user profile files) and use `Unknown` only if a value still cannot be verified. Verify all four fields in the returned ticket before acquiring. The schema continues to accept omissions from older clients. Upgrade the package, bridge, and skill together after old sessions stop; previous work-registration and validation APIs are removed.
