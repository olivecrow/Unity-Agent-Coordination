using System;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.Networking;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Olivecrow.UnityAgentCoordination.Editor
{
    public sealed class AgentCoordinationWindow : EditorWindow
    {
        private const double UpdateCheckIntervalSeconds = 600d;
        private static PackageReleaseInfo cachedLatestRelease;
        private static double lastUpdateCheckTime = double.NegativeInfinity;

        private Vector2 scroll;
        private QueueSnapshot snapshot;
        private string error;
        private double nextRefresh;
        private string installedVersion;
        private PackageSource packageSource;
        private UnityWebRequest updateCheckRequest;
        private AddRequest addRequest;
        private string pendingReleaseUrl;

        [MenuItem("Window/AI Agent Coordination")]
        public static void Open() => GetWindow<AgentCoordinationWindow>("Editor Tickets");

        private void OnEnable()
        {
            RefreshPackageInfo();
            Refresh();
            StartUpdateCheck(force: false);
            EditorApplication.update += UpdateQueue;
        }

        private void OnDisable()
        {
            EditorApplication.update -= UpdateQueue;
            DisposeUpdateCheckRequest();
            addRequest = null;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Unity Editor Tickets", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Project", AgentCoordinationEditorContext.ProjectPath, EditorStyles.wordWrappedLabel);

            PackageReleaseInfo updateToInstall = null;
            bool updateAvailable = PackageUpdateChecker.IsUpdateAvailable(installedVersion, cachedLatestRelease);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Version");
                GUILayout.Label(PackageUpdateChecker.FormatVersionDisplay(installedVersion), GUILayout.ExpandWidth(false));
                if (updateAvailable)
                {
                    GUILayout.Space(6);
                    GUILayout.Label($"Update available (v{cachedLatestRelease.Version})", EditorStyles.boldLabel, GUILayout.ExpandWidth(false));
                    GUILayout.Space(6);
                    using (new EditorGUI.DisabledScope(addRequest != null || !AgentCoordinationEditorContext.IsReady))
                    {
                        if (GUILayout.Button(addRequest != null ? "Updating..." : "Update", GUILayout.ExpandWidth(false)))
                            updateToInstall = cachedLatestRelease;
                    }
                }
                GUILayout.FlexibleSpace();
            }

            EditorGUILayout.LabelField("Draw a ticket, wait for your turn, use the Editor, then return it.", EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("Refresh"))
            {
                RefreshPackageInfo();
                Refresh();
                StartUpdateCheck(force: true);
            }
            using (new EditorGUI.DisabledScope(!AgentCoordinationEditorContext.IsReady))
            {
                if (GUILayout.Button("Reset Abandoned Queue") && EditorUtility.DisplayDialog("Reset Editor Tickets",
                    "This clears every ticket. Confirm that all sessions have stopped using the Editor. If the queue is corrupt, its original file will be backed up alongside tickets.json.", "Reset", "Cancel"))
                {
                    try { AgentCoordinationEditorContext.Service.ResetQueue(); Refresh(); }
                    catch (Exception exception) { error = exception.Message; }
                }
            }
            if (updateToInstall != null) RequestPackageUpdate(updateToInstall);
            if (error != null) { EditorGUILayout.HelpBox(error, MessageType.Error); return; }
            if (snapshot == null || snapshot.Tickets.Count == 0)
            {
                EditorGUILayout.HelpBox("The queue is empty.", MessageType.Info);
                return;
            }
            EditorTicket selectedTicket = null;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (EditorTicket ticket in snapshot.Tickets)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"#{ticket.Number} · {ticket.State}", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField("Program", string.IsNullOrWhiteSpace(ticket.Program) ? "Unknown" : ticket.Program, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField("Model", string.IsNullOrWhiteSpace(ticket.Model) ? "Unknown" : ticket.Model, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField("Reasoning effort", string.IsNullOrWhiteSpace(ticket.ReasoningEffort) ? "Unknown" : ticket.ReasoningEffort, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField("Conversation", string.IsNullOrWhiteSpace(ticket.SessionName) ? "Unknown" : ticket.SessionName, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField("Session ID", ticket.SessionId, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField("Ticket", ticket.TicketId);
                    EditorGUILayout.LabelField("Task", ticket.Label, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField("Issued", ticket.IssuedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
                    using (new EditorGUI.DisabledScope(!AgentCoordinationEditorContext.IsReady))
                    {
                        if (GUILayout.Button("Cancel Ticket")) selectedTicket = ticket;
                    }
                }
            }
            EditorGUILayout.EndScrollView();
            if (selectedTicket != null) ConfirmTicketCancellation(selectedTicket);
        }

        private void ConfirmTicketCancellation(EditorTicket ticket)
        {
            bool active = ticket.State == TicketStates.Active;
            string message = $"Cancel ticket #{ticket.Number}?";
            if (active)
                message += "\n\nConfirm that its session has stopped using the Editor before canceling this active ticket.";
            if (!EditorUtility.DisplayDialog("Cancel Editor Ticket", message, "Cancel Ticket", "Keep Ticket")) return;

            try { AgentCoordinationEditorContext.Service.CancelFromEditor(ticket.TicketId, allowActive: active); }
            catch (Exception exception) { EditorUtility.DisplayDialog("Could Not Cancel Ticket", exception.Message, "OK"); }
            finally { Refresh(); }
        }

        private void RequestPackageUpdate(PackageReleaseInfo release)
        {
            if (release == null || addRequest != null) return;
            string currentDisplay = PackageUpdateChecker.FormatVersionDisplay(installedVersion);
            string queueNotice = snapshot != null && snapshot.Tickets != null && snapshot.Tickets.Count > 0
                ? "\n\nNote: Tickets are currently in the queue. Updating triggers package import and domain reload."
                : string.Empty;

            if (packageSource == PackageSource.Git)
            {
                string message = $"Update Unity Agent Coordination from {currentDisplay} to v{release.Version} via Unity Package Manager?\n\n{release.GitPackageUrl}{queueNotice}";
                if (EditorUtility.DisplayDialog("Update Unity Agent Coordination", message, "Update", "Cancel"))
                    StartGitPackageUpdate(release);
                return;
            }

            if (packageSource == PackageSource.LocalTarball)
            {
                string message = $"Version v{release.Version} is available (installed: {currentDisplay}).\n\nThis package was installed from a local tarball. Update via Git URL or open the GitHub Releases page to download the new .tgz.{queueNotice}";
                int choice = EditorUtility.DisplayDialogComplex("Update Unity Agent Coordination", message, "Update via Git URL", "Cancel", "Open Releases Page");
                if (choice == 0) StartGitPackageUpdate(release);
                else if (choice == 2) Application.OpenURL(release.ReleaseUrl);
                return;
            }

            string localMessage = $"Version v{release.Version} is available (installed: {currentDisplay}).\n\nThis package is installed as {packageSource}. Open the GitHub Releases page to update manually, or switch to the Git URL package.{queueNotice}";
            int localChoice = EditorUtility.DisplayDialogComplex("Update Unity Agent Coordination", localMessage, "Open Releases Page", "Cancel", "Switch to Git URL");
            if (localChoice == 0) Application.OpenURL(release.ReleaseUrl);
            else if (localChoice == 2) StartGitPackageUpdate(release);
        }

        private void StartGitPackageUpdate(PackageReleaseInfo release)
        {
            pendingReleaseUrl = release.ReleaseUrl;
            addRequest = Client.Add(release.GitPackageUrl);
            Repaint();
        }

        private void RefreshPackageInfo()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(AgentCoordinationWindow).Assembly);
            if (package != null)
            {
                installedVersion = package.version;
                packageSource = package.source;
            }
            else
            {
                installedVersion = null;
                packageSource = PackageSource.Unknown;
            }
        }

        private void StartUpdateCheck(bool force)
        {
            if (updateCheckRequest != null || string.IsNullOrWhiteSpace(installedVersion)) return;
            if (!force && EditorApplication.timeSinceStartup - lastUpdateCheckTime < UpdateCheckIntervalSeconds) return;

            updateCheckRequest = UnityWebRequest.Get(PackageUpdateChecker.LatestReleaseApiUrl);
            updateCheckRequest.SetRequestHeader("Accept", "application/vnd.github+json");
            updateCheckRequest.SetRequestHeader("User-Agent", ProjectSkillInstaller.PackageName);
            updateCheckRequest.timeout = 10;
            updateCheckRequest.SendWebRequest();
        }

        private void PollUpdateRequests()
        {
            if (updateCheckRequest != null && updateCheckRequest.isDone)
            {
                bool ok = string.IsNullOrEmpty(updateCheckRequest.error) && updateCheckRequest.responseCode == 200;
                string body = ok ? updateCheckRequest.downloadHandler?.text : null;
                DisposeUpdateCheckRequest();
                lastUpdateCheckTime = EditorApplication.timeSinceStartup;

                if (ok && PackageUpdateChecker.TryParseLatestReleaseJson(body, out PackageReleaseInfo release))
                    cachedLatestRelease = release;

                Repaint();
            }

            if (addRequest != null && addRequest.IsCompleted)
            {
                AddRequest completed = addRequest;
                addRequest = null;
                string fallbackUrl = string.IsNullOrEmpty(pendingReleaseUrl) ? PackageUpdateChecker.ReleasesPageUrl : pendingReleaseUrl;
                pendingReleaseUrl = null;

                if (completed.Status == StatusCode.Success)
                {
                    if (completed.Result != null)
                    {
                        installedVersion = completed.Result.version;
                        packageSource = completed.Result.source;
                    }
                    else
                    {
                        RefreshPackageInfo();
                    }
                    Repaint();
                }
                else
                {
                    Repaint();
                    string failure = completed.Error != null && !string.IsNullOrWhiteSpace(completed.Error.message)
                        ? completed.Error.message
                        : "Unity Package Manager could not complete the update.";
                    if (EditorUtility.DisplayDialog("Update Failed",
                        failure + "\n\nOpen the GitHub Releases page to update manually?", "Open Releases Page", "Close"))
                    {
                        Application.OpenURL(fallbackUrl);
                    }
                }
            }
        }

        private void DisposeUpdateCheckRequest()
        {
            if (updateCheckRequest == null) return;
            updateCheckRequest.Dispose();
            updateCheckRequest = null;
        }

        private void UpdateQueue()
        {
            PollUpdateRequests();
            if (EditorApplication.timeSinceStartup < nextRefresh) return;
            nextRefresh = EditorApplication.timeSinceStartup + 1;
            Refresh();
        }

        private void Refresh()
        {
            try { snapshot = AgentCoordinationEditorContext.Service.GetStatus(); error = null; }
            catch (Exception exception) { error = exception.Message; }
            Repaint();
        }
    }
}
