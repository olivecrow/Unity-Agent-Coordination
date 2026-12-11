# Changelog

[English](CHANGELOG.md) | [한국어](CHANGELOG.ko.md)

All notable changes to this package are documented here.

## 0.9.0 - 2026-12-12

- Display the installed package version in `Window > AI Agent Coordination`, check GitHub Releases asynchronously for newer stable versions, and show an English `Update available (vX.Y.Z)` notice with an **Update** button next to the version only when an update is available. Add SemVer and GitHub release parsing unit tests (`PackageUpdateCheckerTests`).
- Add the repository Git URL to `package.json`, the bundled skill, protocol docs, and README, and guide agents to check for updates once per conversation (best-effort, non-blocking) and ask the user before updating.
- Strengthen waiting-time guidance so agents use ticket wait time productively instead of idling (for both watcher and polling modes), and instruct agents to write ticket `label` task descriptions in the user's conversation language.

## 0.8.0 - 2026-12-10

- Migrate agents and custom bridges to `manage_unity_project_tickets` or `ExecuteProjectJson` so every queue command verifies `project_path` and fails closed with `project_mismatch` across multiple open Unity Editors. All public queue mutation paths require `project_path`; do not fall back to legacy v0.7.1 unchecked entry points (`manage_unity_agent_coordination` / `ExecuteJson`).
- Resolve Windows project aliases and preserve Unicode whitespace in project identity. Resume interrupted skill updates, back up corrupt queue data on operator reset, and deliver turn notifications on long project paths.
- Reorganize the bundled agent skill and protocol reference with linear step-by-step execution, bridge-agnostic Editor targeting guidance, complete `error_code` handling and JSON schemas, simplified full Editor save instructions (`File > Save` and open window saves), and hardened `wait_for_turn.ps1` (`Renamed` and `Created` watcher events).

## 0.7.1 - 2026-12-04

- Guide agents to verify an available bridge for the target Unity Editor, including Unity CLI with Unity Pipeline or Coplay MCP. If one bridge fails, try another configured route and check ticket status before retrying an uncertain operation.

## 0.7.0 - 2026-11-27

- Add **Cancel Ticket** to each ticket in the Editor window. Canceling one ticket preserves the rest of the queue and notifies the next eligible session. Canceling an active ticket requires confirmation that its session has stopped using the Editor.
- Require agents to look up and submit the program, model, reasoning effort, and conversation title before drawing a ticket and verify the recorded values before acquiring it. Use `Unknown` only after checking available sources. Existing clients can still omit these fields at the API level.

## 0.6.1 - 2026-11-19

- Update the bundled skill to run Unity's Ctrl+S save before and after Editor work and save pending changes in windows such as Shader Graph.

## 0.6.0 - 2026-11-16

- Add optional local file notifications for waiting agents. A PowerShell 7 watcher receives the next-ticket hint without polling Unity; agents still verify status and acquire normally.
- Preserve FIFO behavior and compatibility with older clients; notification failures and timeouts fall back to status checks, and finished conversations cannot be restarted by the notification.
- Upgrade existing unmodified project skills to include the watcher while preserving user-owned files.

## 0.5.2 - 2026-11-15

- Record and display the agent program, model, reasoning effort, and conversation name on tickets. Unknown values remain explicit and older clients and queues remain compatible.
- Wait for the package to become available before installing the project-local skill after an Editor domain reload.

## 0.5.1 - 2026-11-11

- Scope ticket ownership to one active conversation turn: release active tickets or cancel waiting tickets before a final response or pausing for user input, even when the same conversation will continue.
- Require cleanup verification, explicit reporting of unresolved cleanup, and a fresh FIFO ticket when resuming. Align the bundled skill, default prompt, English/Korean documentation, and MCP tool descriptions; turn endings are not detected automatically.

## 0.5.0 - 2026-10-19

- Replace the previous coordination system with one project-local FIFO ticket queue: enqueue, status, acquire, release, and cancel.
- Remove work registration, revision fields, repository/worktree identity, path claims, roles, Editor-owner handoff, and the separate compilation/test/commit-validation runner.
- Remove required Newtonsoft JSON and Unity Test Framework package dependencies; Core and Editor use built-in Unity/.NET APIs. Coplay remains an optional transport adapter.
- Preserve active tickets across domain reload and keep ticket numbers ordered under a cross-process lock. Tickets do not expire automatically.
- Add no-VCS JSON lifecycle, ownership, cancellation, concurrency, persistence, and project-isolation regression coverage.
- Breaking change: the old command schema and stored coordination state are not migrated. Stop old sessions before upgrading.

## 0.4.0 - 2026-10-18

- Automatically register the Codex skill in the consuming project's `.agents/skills/unity-agent-coordination` after Unity imports the package.
- Track managed file hashes, update only unmodified files, and remove only package-owned files during normal Package Manager removal. Preserve user modifications and unmanaged skills with a warning.
- Scope the skill to the consuming project and its installed package; remove user-global skill installation and automatic package bootstrap.
- Add filesystem regression tests covering installation, repeated registration, updates, removal, and user changes.
- Document reference-assembly compilation and isolated tests separately from live Editor callback and Unity Test Runner validation.

## 0.3.0 - 2026-08-29

- Added a commit-optional Editor access queue for imports, compilation, Console inspection, tests, Play Mode, builds, serialized edits, and custom operations.
- Added explicit `session_id` support so one logical agent and one HEAD can own multiple independent work sessions; omitted session IDs remain backward-compatible with `agent_id`.
- Added FIFO Editor access leases, optional request idempotency keys, heartbeat expiry, cancellation, and mutual exclusion with exact-SHA validation.
- Required path-specific Editor access requests to stay within the requesting session's existing claims while allowing scope-free operations such as Console inspection.
- Migrated persisted coordination state to schema version 2 and exposed Editor access sessions and requests in the status window and transport-neutral API.
- Added explicit NUnit and Newtonsoft JSON precompiled references to the Editor test assembly so public router signatures compile in consuming tests.
- Confirmed `com.unity.nuget.newtonsoft-json` as a required UPM dependency that is resolved automatically with the package.
- Updated the bundled Codex skill to reuse existing package installations and bootstrap the tagged Git UPM dependency only when the package is absent.
- Documented that package installation does not install or replace the project's Unity MCP provider.

## 0.2.0 - 2026-08-28

- Renamed the package and assemblies under the `Olivecrow.UnityAgentCoordination` namespace.
- Added a public transport-neutral C#/JSON command router.
- Removed Coplay Unity MCP from mandatory package dependencies.
- Moved Coplay registration into an optional version-defined adapter supporting HTTP and stdio transports.
- Changed the package UI and default documentation to English and added separate Korean documentation.
- Removed the package manifest's minimum Unity version and documented Unity `6000.3.22f1` as the tested version instead.
- Changed the default state root to `%LOCALAPPDATA%/Olivecrow/UnityAgentCoordination`.

## 0.1.1

- Added structured work kind, phase, summary, start time, and heartbeat time.
- Improved the Editor window with live work and validation-queue views.
- Added stale-agent cleanup for claims and queued validation.
- Clarified that Unity projects use one existing canonical Editor and do not create extra worktrees by default.

## 0.1.0

- Added repository-wide path claims and agent heartbeats shared across Git worktrees.
- Added a serial validation queue for compilation and EditMode/PlayMode tests.
- Added exact-SHA validation, owner handoff, atomic cleanup, and stale owner recovery.
- Added the first MCP adapter and agent operating instructions.
