using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using NUnit.Framework;

namespace Olivecrow.UnityAgentCoordination.Tests
{
    public sealed class CommandRouterTests
    {
        private string root;
        private CoordinationStore store;
        private CoordinationService service;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "ticket-protocol-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            store = new CoordinationStore(root);
            service = new CoordinationService(store);
        }

        [TearDown]
        public void TearDown() { store.Dispose(); Directory.Delete(root, true); }

        [Test]
        public void PublicJsonLifecycleWorksInAVcsFreeProject()
        {
            CoordinationCommandResult a = CoordinationProtocol.ExecuteJson(QueueJson.Serialize(new CoordinationCommand
                { Action = "enqueue", ProjectPath = root, SessionId = "a", Label = "씬 검사" }), service);
            CoordinationCommandResult b = Dispatch("enqueue", "b", null);
            Assert.That(a.Success && b.Success, Is.True);
            Assert.That(a.Ticket.Label, Is.EqualTo("씬 검사"));
            Assert.That(b.Queue.NextTicketId, Is.EqualTo(a.Ticket.TicketId));
            Assert.That(Dispatch("acquire", "b", b.Ticket.TicketId).ErrorCode, Is.EqualTo("not_your_turn"));
            Assert.That(Dispatch("acquire", "a", a.Ticket.TicketId).Success, Is.True);
            Assert.That(Dispatch("acquire", "b", b.Ticket.TicketId).ErrorCode, Is.EqualTo("editor_busy"));
            Assert.That(Dispatch("release", "a", a.Ticket.TicketId).Queue.NextTicketId, Is.EqualTo(b.Ticket.TicketId));
            Assert.That(Dispatch("acquire", "b", b.Ticket.TicketId).Success, Is.True);
            CoordinationCommandResult completed = Dispatch("release", "b", b.Ticket.TicketId);
            Assert.That(completed.Queue.Tickets, Is.Empty);
            Assert.That(QueueJson.Deserialize<CoordinationCommandResult>(completed.ToJson()).Success, Is.True);
            Assert.That(Directory.Exists(Path.Combine(root, ".git")), Is.False);
        }

        [Test]
        public void EnqueueMetadataSurvivesStorageAndStatusAndRetryKeepsOriginal()
        {
            string json = QueueJson.Serialize(new CoordinationCommand { Action = "enqueue", ProjectPath = root,
                SessionId = "a", Program = "Codex", Model = "Model A", ReasoningEffort = "high", SessionName = "씬 작업" });
            CoordinationCommandResult issued = CoordinationProtocol.ExecuteJson(json, service);
            Assert.That(issued.Success, Is.True);
            CoordinationCommandResult status = CoordinationProtocol.ExecuteJson("{\"action\":\"status\"}", service);
            EditorTicket ticket = QueueJson.Deserialize<CoordinationCommandResult>(status.ToJson()).Queue.Tickets[0];
            Assert.That(ticket.Program, Is.EqualTo("Codex"));
            Assert.That(ticket.Model, Is.EqualTo("Model A"));
            Assert.That(ticket.ReasoningEffort, Is.EqualTo("high"));
            Assert.That(ticket.SessionName, Is.EqualTo("씬 작업"));
            Assert.That(service.Enqueue("a", program: "Other").Program, Is.EqualTo("Codex"));
        }

        [Test]
        public void StatusDoesNotRequireSessionRegistration()
        {
            CoordinationCommandResult result = CoordinationProtocol.ExecuteJson("{\"action\":\"status\"}", service);
            Assert.That(result.Success, Is.True);
            Assert.That(result.Queue.Tickets, Is.Empty);
        }

        [Test]
        public void EmptyMalformedAndNonObjectPayloadsReturnStableErrors()
        {
            Assert.That(CoordinationProtocol.ExecuteJson(null, service).ErrorCode, Is.EqualTo("parameters_required"));
            foreach (string json in new[] { "[]", "null", "{", "false" })
                Assert.That(CoordinationProtocol.ExecuteJson(json, service).ErrorCode, Is.EqualTo("invalid_json"), json);
            Assert.That(CoordinationProtocol.ExecuteJson("{}", service).ErrorCode, Is.EqualTo("missing_parameter"));
        }

        [Test]
        public void CommandsRequireOnlyTheirSessionAndTicketFields()
        {
            Assert.That(CoordinationProtocol.ExecuteJson("{\"action\":\"enqueue\"}", service).ErrorCode, Is.EqualTo("missing_parameter"));
            Assert.That(Dispatch("acquire", "a", null).ErrorCode, Is.EqualTo("missing_parameter"));
            Assert.That(Dispatch("release", "a", "missing").ErrorCode, Is.EqualTo("ticket_not_found"));
        }

        [Test]
        public void EditorReadinessIsEnforcedThroughTheJsonProtocol()
        {
            EditorTicket ticket = service.Enqueue("a");
            var command = new CoordinationCommand { Action = "acquire", ProjectPath = root, SessionId = "a", TicketId = ticket.TicketId };
            Assert.That(CoordinationProtocol.ExecuteJson(QueueJson.Serialize(command), service, () => false).ErrorCode, Is.EqualTo("editor_busy"));
            Assert.That(CoordinationProtocol.ExecuteJson(QueueJson.Serialize(command), service, () => true).Success, Is.True);
        }

        [Test]
        public void UnknownActionsDoNotEnterASecondWorkflow()
        {
            CoordinationCommandResult result = Dispatch("unknown", "a", null);
            Assert.That(result.ErrorCode, Is.EqualTo("unknown_action"));
            Assert.That(result.ProjectPath, Is.EqualTo(store.ProjectPath));
            Assert.That(service.GetStatus().Tickets, Is.Empty);
        }

        [Test]
        public void AllResponsesEchoNormalizedProjectPath()
        {
            CoordinationCommandResult status = CoordinationProtocol.ExecuteJson("{\"action\":\"status\"}", service);
            Assert.That(status.Success, Is.True);
            Assert.That(status.ProjectPath, Is.EqualTo(store.ProjectPath));
            Assert.That(QueueJson.Deserialize<CoordinationCommandResult>(status.ToJson()).ProjectPath, Is.EqualTo(store.ProjectPath));

            CoordinationCommandResult missing = Dispatch("release", "a", "missing");
            Assert.That(missing.Success, Is.False);
            Assert.That(missing.ErrorCode, Is.EqualTo("ticket_not_found"));
            Assert.That(missing.ProjectPath, Is.EqualTo(store.ProjectPath));
        }

        [Test]
        public void MatchingProjectPathAcceptsSlashesTrailingSeparatorParentSegmentsAndWindowsCase()
        {
            string forwardSlash = root.Replace('\\', '/') + "/";
            string parentSegment = Path.Combine(root, "Assets", "..");
            string[] equivalents = Environment.OSVersion.Platform == PlatformID.Win32NT
                ? new[] { root, forwardSlash, parentSegment, root.ToUpperInvariant(), root.ToLowerInvariant() }
                : new[] { root, forwardSlash, parentSegment };

            foreach (string candidate in equivalents)
            {
                CoordinationCommandResult result = Dispatch("status", null, null, candidate, requireProjectPath: true);
                Assert.That(result.Success, Is.True, candidate);
                Assert.That(result.ProjectPath, Is.EqualTo(store.ProjectPath), candidate);
            }
        }

        [Test]
        public void MismatchedProjectPathFailsClosedWithoutMutatingQueue()
        {
            EditorTicket existing = service.Enqueue("owner-session");
            service.Acquire("owner-session", existing.TicketId);

            string otherProject = Path.Combine(Path.GetDirectoryName(root), "other-unity-project-" + Guid.NewGuid().ToString("N"));
            foreach (string action in new[] { "status", "enqueue", "acquire", "release", "cancel" })
            {
                CoordinationCommandResult result = Dispatch(action, "other-session", existing.TicketId, otherProject, requireProjectPath: true);
                Assert.That(result.Success, Is.False, action);
                Assert.That(result.ErrorCode, Is.EqualTo("project_mismatch"), action);
                Assert.That(result.ProjectPath, Is.EqualTo(store.ProjectPath), action);
                Assert.That(result.Message, Does.Contain(store.ProjectPath), action);
            }

            QueueSnapshot after = service.GetStatus();
            Assert.That(after.ActiveTicketId, Is.EqualTo(existing.TicketId));
            Assert.That(after.Tickets, Has.Count.EqualTo(1));
        }

        [Test]
        public void RelativeBlankOrDriveRelativeProjectPathsFailClosed()
        {
            string[] invalid = Environment.OSVersion.Platform == PlatformID.Win32NT
                ? new[] { "", "   ", ".", "..", "bonk-block", "../other", "\\root-relative", "C:drive-relative",
                    "<Unity-project-path>", root + "|", root + "\0", root + ".", root + " " }
                : new[] { "", "   ", ".", "..", "bonk-block", "../other" };

            foreach (string candidate in invalid)
            {
                CoordinationCommandResult result = Dispatch("enqueue", "a", null, candidate, requireProjectPath: false);
                Assert.That(result.Success, Is.False, candidate);
                Assert.That(result.ErrorCode, Is.EqualTo(string.IsNullOrWhiteSpace(candidate) ? "missing_parameter" : "invalid_project_path"), candidate);
                Assert.That(result.ProjectPath, Is.EqualTo(store.ProjectPath), candidate);
            }

            Assert.That(service.GetStatus().Tickets, Is.Empty);
        }

        [Test]
        public void RequireProjectPathRejectsOmissionAndRunsFullLifecycleWhenMatched()
        {
            CoordinationCommandResult omitted = Dispatch("enqueue", "a", null, projectPath: null, requireProjectPath: true);
            Assert.That(omitted.Success, Is.False);
            Assert.That(omitted.ErrorCode, Is.EqualTo("missing_parameter"));
            Assert.That(omitted.ProjectPath, Is.EqualTo(store.ProjectPath));
            Assert.That(service.GetStatus().Tickets, Is.Empty);

            CoordinationCommandResult blank = Dispatch("status", null, null, projectPath: "   ", requireProjectPath: true);
            Assert.That(blank.Success, Is.False);
            Assert.That(blank.ErrorCode, Is.EqualTo("missing_parameter"));

            CoordinationCommandResult enqueued = Dispatch("enqueue", "a", null, root, requireProjectPath: true);
            Assert.That(enqueued.Success, Is.True);
            Assert.That(enqueued.ProjectPath, Is.EqualTo(store.ProjectPath));
            Assert.That(Dispatch("acquire", "a", enqueued.Ticket.TicketId, root, requireProjectPath: true).Success, Is.True);
            CoordinationCommandResult released = Dispatch("release", "a", enqueued.Ticket.TicketId, root, requireProjectPath: true);
            Assert.That(released.Success, Is.True);
            Assert.That(released.Queue.Tickets, Is.Empty);
            Assert.That(released.ProjectPath, Is.EqualTo(store.ProjectPath));
        }

        [Test]
        public void AllPublicMutationPathsRequireTheProjectEvenWithStrictModeDisabled()
        {
            EditorTicket owner = service.Enqueue("owner");
            foreach (string action in new[] { "enqueue", "acquire", "release", "cancel" })
            {
                var cmd = new CoordinationCommand { Action = action, SessionId = "owner", TicketId = owner.TicketId };
                Assert.That(CoordinationProtocol.Execute(cmd, service).ErrorCode, Is.EqualTo("missing_parameter"));
                Assert.That(CoordinationProtocol.ExecuteJson(QueueJson.Serialize(cmd), service, null, false).ErrorCode,
                    Is.EqualTo("missing_parameter"));
            }
            Assert.That(service.GetStatus().NextTicketId, Is.EqualTo(owner.TicketId));
        }

        [Test]
        public void WindowsShortPathTargetsTheSameQueue()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) Assert.Ignore("Windows directory aliases");
            var name = new StringBuilder(32768);
            if (GetShortPathNameW(root, name, name.Capacity) == 0 || name.ToString() == root)
                Assert.Ignore("No 8.3 alias on this volume");
            var issued = Dispatch("enqueue", "short-name", null, name.ToString(), true);
            Assert.That(issued.Success, Is.True, issued.Message);
            Assert.That(issued.ProjectPath, Is.EqualTo(store.ProjectPath));
            using (var aliasStore = new CoordinationStore(name.ToString()))
                Assert.That(new CoordinationService(aliasStore).GetStatus().NextTicketId, Is.EqualTo(issued.Ticket.TicketId));
        }

        [Test]
        public void TrailingUnicodeWhitespaceNeverSelectsTheNeighbouringQueue()
        {
            string plain = Directory.CreateDirectory(Path.Combine(root, "Game")).FullName;
            string wide = plain + "\u3000";
            bool windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
            if (windows) Assert.That(CreateDirectoryW(wide, IntPtr.Zero), Is.True);
            else Directory.CreateDirectory(wide);
            try
            {
                using (var plainStore = new CoordinationStore(plain))
                {
                    var plainService = new CoordinationService(plainStore);
                    var cmd = new CoordinationCommand { Action = "enqueue", ProjectPath = wide, SessionId = "wide" };
                    var response = CoordinationProtocol.Execute(cmd, plainService, null, true);
                    Assert.That(response.ErrorCode, Is.EqualTo("project_mismatch"));
                    Assert.That(plainService.GetStatus().Tickets, Is.Empty);
                    // Some Windows volumes do not issue short names. Older Mono cannot write
                    // to these directories there and must fail closed instead.
                    var alias = new StringBuilder(32768);
                    if (windows && Path.GetFullPath(wide) != wide &&
                        (GetShortPathNameW(wide, alias, alias.Capacity) == 0 || Path.GetFullPath(alias.ToString()) != alias.ToString()))
                    {
                        Assert.Throws<IOException>(() => new CoordinationStore(wide));
                        return;
                    }
                    using (var wideStore = new CoordinationStore(wide))
                    {
                        var wideService = new CoordinationService(wideStore);
                        var own = CoordinationProtocol.Execute(cmd, wideService, null, true);
                        Assert.That(own.Success, Is.True, own.Message);
                        Assert.That(own.ProjectPath, Is.EqualTo(wide));
                        Assert.That(plainService.GetStatus().Tickets, Is.Empty);
                        Directory.Delete(Path.GetDirectoryName(wideStore.StatePath), true);
                        Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(wideStore.StatePath)));
                    }
                }
            }
            finally { if (windows) RemoveDirectoryW(wide); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetShortPathNameW(string path, StringBuilder result, int size);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool CreateDirectoryW(string path, IntPtr security);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool RemoveDirectoryW(string path);

        private CoordinationCommandResult Dispatch(string action, string session, string ticket)
            => Dispatch(action, session, ticket, root);

        private CoordinationCommandResult Dispatch(string action, string session, string ticket,
            string projectPath, bool requireProjectPath = false)
            => CoordinationProtocol.ExecuteJson(QueueJson.Serialize(new CoordinationCommand
                { Action = action, ProjectPath = projectPath, SessionId = session, TicketId = ticket }),
                service, null, requireProjectPath);
    }
}
