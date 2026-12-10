using System;
using UnityEditor;
using UnityEngine;

namespace Olivecrow.UnityAgentCoordination.Editor
{
    public sealed class AgentCoordinationWindow : EditorWindow
    {
        private Vector2 scroll;
        private QueueSnapshot snapshot;
        private string error;
        private double nextRefresh;

        [MenuItem("Window/AI Agent Coordination")]
        public static void Open() => GetWindow<AgentCoordinationWindow>("Editor Tickets");

        private void OnEnable() { Refresh(); EditorApplication.update += UpdateQueue; }
        private void OnDisable() { EditorApplication.update -= UpdateQueue; }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Unity Editor Tickets", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Project", AgentCoordinationEditorContext.ProjectPath, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Draw a ticket, wait for your turn, use the Editor, then return it.", EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("Refresh")) Refresh();
            using (new EditorGUI.DisabledScope(!AgentCoordinationEditorContext.IsReady))
            {
                if (GUILayout.Button("Reset Abandoned Queue") && EditorUtility.DisplayDialog("Reset Editor Tickets",
                    "This clears every ticket. Confirm that all sessions have stopped using the Editor. If the queue is corrupt, its original file will be backed up alongside tickets.json.", "Reset", "Cancel"))
                {
                    try { AgentCoordinationEditorContext.Service.ResetQueue(); Refresh(); }
                    catch (Exception exception) { error = exception.Message; }
                }
            }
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

        private void UpdateQueue()
        {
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
