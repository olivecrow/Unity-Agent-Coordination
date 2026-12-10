using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Olivecrow.UnityAgentCoordination.Editor
{
    [InitializeOnLoad]
    internal static class ProjectSkillRegistration
    {
        private static double nextInstallAttempt;
        private static string lastInstallError;

        static ProjectSkillRegistration()
        {
            EditorApplication.update += InstallWhenAvailable;
            Events.registeringPackages += OnRegisteringPackages;
        }

        private static string ProjectPath => Path.Combine(Application.dataPath, "..");

        private static void InstallWhenAvailable()
        {
            if (EditorApplication.timeSinceStartup < nextInstallAttempt) return;
            PackageInfo package = PackageInfo.FindForAssembly(typeof(ProjectSkillRegistration).Assembly);
            if (package == null || package.name != ProjectSkillInstaller.PackageName) return;
            try
            {
                ProjectSkillInstaller.Install(ProjectPath, package.resolvedPath, Warn);
                EditorApplication.update -= InstallWhenAvailable;
            }
            catch (System.Exception exception) when (exception is IOException || exception is System.UnauthorizedAccessException)
            {
                nextInstallAttempt = EditorApplication.timeSinceStartup + 30;
                if (lastInstallError != exception.Message) Warn(exception.Message + " Retrying in 30 seconds.");
                lastInstallError = exception.Message;
            }
        }

        private static void OnRegisteringPackages(PackageRegistrationEventArgs changes)
        {
            foreach (PackageInfo package in changes.removed)
            {
                if (package.name != ProjectSkillInstaller.PackageName)
                {
                    continue;
                }

                EditorApplication.update -= InstallWhenAvailable;
                try
                {
                    ProjectSkillInstaller.Remove(ProjectPath, Warn);
                }
                catch (IOException exception)
                {
                    Warn(exception.Message);
                }
                catch (System.UnauthorizedAccessException exception)
                {
                    Warn(exception.Message);
                }
            }
        }

        private static void Warn(string message)
        {
            Debug.LogWarning("[Unity Agent Coordination] " + message);
        }
    }
}
