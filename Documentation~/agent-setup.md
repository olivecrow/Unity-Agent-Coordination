# Agent Setup

[English](agent-setup.md) | [한국어](agent-setup.ko.md)

## Project-local Codex skill

After package import and compilation, Editor initialization copies `Skills~/unity-agent-coordination` to the Unity project's `.agents/skills/unity-agent-coordination`. No user-global skill or automatic `AGENTS.md` edit is needed. The installer updates unchanged managed files and preserves unmanaged/user-modified skills with a warning. Normal Package Manager removal cleans up unchanged package-owned files. Removal while Unity is closed may leave the project-local copy; its instructions stop if the package is absent.

Remove a previous global copy only after confirming the project-local skill exists. Review and commit or ignore generated project-local files according to the project's normal workflow. This administrative choice does not affect ticket ownership.

After updating the package, verify that the generated project-local skill contains the active-turn cleanup rule. If user modifications prevented the installer from updating it, merge this rule into that copy while preserving those modifications.

## Choose an available Unity bridge

Use an available bridge that can call `UnityAgentCoordinationCommandRouter.ExecuteJson(string)` inside the target Editor. Verify the project or Editor instance and confirm that a `status` request returns the ticket queue. If one route fails, try another configured route for that Editor. Keep your session and ticket IDs when switching, and use `status` to reconcile a missing or ambiguous response before retrying a ticket command.

- **Unity CLI with Unity Pipeline**. Check connectivity with `unity status --project-path <Unity-project-path>`. Pass the following C# body to `unity command --project-path <Unity-project-path> script eval` to read the queue.

  ```csharp
  return Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter
      .ExecuteJson("{\"action\":\"status\"}").ToJson();
  ```

- **Coplay MCP**. The optional Coplay 10.1.2–10.x adapter exposes `manage_unity_agent_coordination`. Select the target Editor instance and send `{"action":"status"}`. Other bridges can forward the same JSON to the router.

For other agents, link [the protocol](mcp-protocol.md) from the project's instructions: enqueue with a unique session ID, wait for your ticket, acquire, and use the Editor only within the current active conversation turn. In finally/cleanup, finish or safely stop operations you started, release an active ticket or cancel a waiting ticket, and verify removal before ending the turn or suspending work for the user's reply, confirmation, or approval. This applies on failure and even if the task will continue in the same conversation; keep the session ID if useful, but enqueue a fresh ticket when resuming. Reconcile uncertain cleanup with `status` and report unresolved cleanup without claiming release. Every participant must honor this protocol; other bridge commands are not intercepted, and the package cannot detect turn endings or user-input waits.

Before enqueueing, agents must look up and send `program`, `model`, `reasoning_effort`, and `session_name`. Check the available runtime and host session metadata for each value and use `Unknown` only if it still cannot be verified. Verify all four fields in the ticket before acquiring. The schema continues to accept omissions from older clients. Upgrade the package, bridge, and skill together after old sessions stop; previous work-registration and validation APIs are removed.
