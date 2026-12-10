namespace Olivecrow.UnityAgentCoordination.Editor
{
    public static class UnityAgentCoordinationCommandRouter
    {
        // A bridge targeting an older package must fail method resolution before it can mutate a queue.
        public static CoordinationCommandResult ExecuteProjectJson(string json)
            => ExecuteJson(json, requireProjectPath: true);

        public static CoordinationCommandResult ExecuteJson(string json)
            => ExecuteJson(json, requireProjectPath: false);

        public static CoordinationCommandResult ExecuteJson(string json, bool requireProjectPath)
            => CoordinationProtocol.ExecuteJson(json, AgentCoordinationEditorContext.Service,
                () => AgentCoordinationEditorContext.IsReady, requireProjectPath);

        public static CoordinationCommandResult Execute(CoordinationCommand command)
            => Execute(command, requireProjectPath: false);

        public static CoordinationCommandResult Execute(CoordinationCommand command, bool requireProjectPath)
            => CoordinationProtocol.Execute(command, AgentCoordinationEditorContext.Service,
                () => AgentCoordinationEditorContext.IsReady, requireProjectPath);
    }
}
