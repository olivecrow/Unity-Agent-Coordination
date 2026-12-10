using System.IO;
using UnityEditor;
using UnityEngine;

namespace Olivecrow.UnityAgentCoordination.Editor
{
    [InitializeOnLoad]
    public static class AgentCoordinationEditorContext
    {
        static AgentCoordinationEditorContext()
        {
            Store = new CoordinationStore(Path.Combine(Application.dataPath, ".."));
            ProjectPath = Store.ProjectPath;
            Service = new CoordinationService(Store);
            AssemblyReloadEvents.beforeAssemblyReload += Store.Dispose;
        }

        public static string ProjectPath { get; }
        public static CoordinationStore Store { get; }
        public static CoordinationService Service { get; }

        public static bool IsReady => !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !BuildPipeline.isBuildingPlayer && EditorApplication.isPlaying == EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
