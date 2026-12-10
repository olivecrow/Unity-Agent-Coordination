using System;
using System.IO;
using System.Runtime.Serialization;

namespace Olivecrow.UnityAgentCoordination
{
    [DataContract]
    public sealed class CoordinationCommand
    {
        [DataMember(Name = "action")] public string Action { get; set; }
        [DataMember(Name = "project_path")] public string ProjectPath { get; set; }
        [DataMember(Name = "session_id")] public string SessionId { get; set; }
        [DataMember(Name = "ticket_id")] public string TicketId { get; set; }
        [DataMember(Name = "label")] public string Label { get; set; }
        [DataMember(Name = "program")] public string Program { get; set; }
        [DataMember(Name = "model")] public string Model { get; set; }
        [DataMember(Name = "reasoning_effort")] public string ReasoningEffort { get; set; }
        [DataMember(Name = "session_name")] public string SessionName { get; set; }
        [DataMember(Name = "notification_token")] public string NotificationToken { get; set; }
    }

    [DataContract]
    public sealed class CoordinationCommandResult
    {
        [DataMember(Name = "success")] public bool Success { get; set; }
        [DataMember(Name = "error_code", EmitDefaultValue = false)] public string ErrorCode { get; set; }
        [DataMember(Name = "message")] public string Message { get; set; }
        [DataMember(Name = "project_path", EmitDefaultValue = false)] public string ProjectPath { get; set; }
        [DataMember(Name = "ticket", EmitDefaultValue = false)] public EditorTicket Ticket { get; set; }
        [DataMember(Name = "queue", EmitDefaultValue = false)] public QueueSnapshot Queue { get; set; }
        public string ToJson() => QueueJson.Serialize(this);
    }

    public static class CoordinationProtocol
    {
        public static CoordinationCommandResult ExecuteJson(string json, CoordinationService service, Func<bool> editorReady = null)
            => ExecuteJson(json, service, editorReady, requireProjectPath: false);

        public static CoordinationCommandResult ExecuteJson(string json, CoordinationService service, Func<bool> editorReady, bool requireProjectPath)
        {
            if (string.IsNullOrWhiteSpace(json)) return Failure("parameters_required", "A JSON command object is required.", service);
            if (!json.TrimStart().StartsWith("{", StringComparison.Ordinal)) return Failure("invalid_json", "A JSON command object is required.", service);
            CoordinationCommand command;
            try { command = QueueJson.Deserialize<CoordinationCommand>(json); }
            catch (SerializationException exception) { return Failure("invalid_json", exception.Message, service); }
            return Execute(command, service, editorReady, requireProjectPath);
        }

        public static CoordinationCommandResult Execute(CoordinationCommand command, CoordinationService service, Func<bool> editorReady = null)
            => Execute(command, service, editorReady, requireProjectPath: false);

        public static CoordinationCommandResult Execute(CoordinationCommand command, CoordinationService service, Func<bool> editorReady, bool requireProjectPath)
        {
            if (command == null) return Failure("parameters_required", "A command object is required.", service);
            if (string.IsNullOrWhiteSpace(command.Action)) return Failure("missing_parameter", "action is required.", service);

            string action = command.Action.Trim().ToLowerInvariant();
            bool mutation = action == "enqueue" || action == "acquire" || action == "release" || action == "cancel";
            CoordinationCommandResult targetError = ValidateTargetProject(command.ProjectPath, service, requireProjectPath || mutation);
            if (targetError != null) return targetError;

            try
            {
                EditorTicket ticket = null;
                switch (action)
                {
                    case "status": break;
                    case "enqueue": ticket = service.Enqueue(command.SessionId, command.Label, command.Program, command.Model, command.ReasoningEffort, command.SessionName, command.NotificationToken); break;
                    case "acquire": ticket = service.Acquire(command.SessionId, command.TicketId, editorReady); break;
                    case "release": ticket = service.Release(command.SessionId, command.TicketId); break;
                    case "cancel": ticket = service.Cancel(command.SessionId, command.TicketId); break;
                    default: return Failure("unknown_action", "Use status, enqueue, acquire, release, or cancel.", service);
                }
                return new CoordinationCommandResult
                {
                    Success = true,
                    Message = "OK",
                    ProjectPath = service.ProjectPath,
                    Ticket = ticket,
                    Queue = service.GetStatus()
                };
            }
            catch (CoordinationException exception) { return Failure(exception.Code, exception.Message, service); }
            catch (IOException exception) { return Failure("storage_error", exception.Message, service); }
            catch (UnauthorizedAccessException exception) { return Failure("storage_error", exception.Message, service); }
        }

        private static CoordinationCommandResult ValidateTargetProject(string requestedProjectPath, CoordinationService service, bool requireProjectPath)
        {
            if (requestedProjectPath == null)
            {
                return requireProjectPath
                    ? Failure("missing_parameter", "project_path is required. Pass the absolute path to the target Unity project folder.", service)
                    : null;
            }

            if (string.IsNullOrWhiteSpace(requestedProjectPath))
            {
                return requireProjectPath
                    ? Failure("missing_parameter", "project_path is required. Pass the absolute path to the target Unity project folder.", service)
                    : Failure("invalid_project_path", "project_path must be an absolute path to the target Unity project folder.", service);
            }

            if (!ProjectIdentity.TryNormalizeAbsolutePath(requestedProjectPath, out string normalizedRequested))
                return Failure("invalid_project_path", "project_path must be an absolute path to the target Unity project folder.", service);

            if (service != null && !ProjectIdentity.PathsEqual(normalizedRequested, service.ProjectPath))
            {
                return Failure("project_mismatch",
                    $"Target project mismatch: requested '{normalizedRequested}', but this Editor is '{service.ProjectPath}'.",
                    service);
            }

            return null;
        }

        private static CoordinationCommandResult Failure(string code, string message, CoordinationService service)
            => new CoordinationCommandResult { Success = false, ErrorCode = code, Message = message, ProjectPath = service?.ProjectPath };
    }
}
