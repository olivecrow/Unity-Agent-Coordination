using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Olivecrow.UnityAgentCoordination.Editor
{
    internal static class ProjectSkillInstaller
    {
        internal const string PackageName = "com.olivecrow.unity-agent-coordination";
        internal const string SkillName = "unity-agent-coordination";
        internal const string OwnershipFile = ".package-owned";
        internal static readonly string[] Files =
        {
            "SKILL.md", "agents/openai.yaml", "references/mcp-protocol.md", "scripts/wait_for_turn.ps1"
        };

        internal static bool Install(string projectPath, string packagePath, Action<string> report)
        {
            string target = GetSkillPath(projectPath);
            // Read the complete source before creating or changing project files.
            packagePath = ProjectIdentity.ForFileIO(ProjectIdentity.NormalizePath(packagePath));
            byte[][] contents = Files.Select(file => File.ReadAllBytes(
                Path.Combine(packagePath, "Skills~", SkillName, file))).ToArray();
            string[] desired = contents.Select(Hash).ToArray();
            if (!Directory.Exists(target))
            {
                string staging = Path.Combine(Path.GetDirectoryName(target), Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try
                {
                    for (int i = 0; i < Files.Length; i++)
                    {
                        string file = Path.Combine(staging, Files[i]);
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        File.WriteAllBytes(file, contents[i]);
                    }
                    File.WriteAllBytes(Path.Combine(staging, OwnershipFile), OwnershipBytes(desired));
                    Directory.Move(staging, target);
                }
                finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
                return true;
            }

            string marker = Path.Combine(target, OwnershipFile);
            var current = new string[Files.Length];
            if (!CanChange(target, marker, report, current, desired))
            {
                return false;
            }

            // Record both generations before the first replacement. A retry (even with a newer
            // package) can finish a partial update while still detecting unrelated user edits.
            if (!current.SequenceEqual(desired))
            {
                string[] transition = desired.Select((hash, i) => current[i] == null || current[i] == hash
                    ? hash : current[i] + " " + hash).ToArray();
                ReplaceFile(marker, OwnershipBytes(transition));
                for (int i = 0; i < Files.Length; i++)
                {
                    if (current[i] == desired[i]) continue;
                    string destination = Path.Combine(target, Files[i]);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    ReplaceFile(destination, contents[i]);
                }
            }

            byte[] ownership = OwnershipBytes(desired);
            if (!File.ReadAllBytes(marker).SequenceEqual(ownership)) ReplaceFile(marker, ownership);

            return true;
        }

        private static byte[] OwnershipBytes(string[] hashes)
            => Encoding.UTF8.GetBytes(PackageName + "\n" + string.Join("\n", hashes) + "\n");

        private static void ReplaceFile(string destination, byte[] bytes)
        {
            string temporary = Path.Combine(Path.GetDirectoryName(destination), Guid.NewGuid().ToString("N"));
            try
            {
                File.WriteAllBytes(temporary, bytes);
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        internal static bool Remove(string projectPath, Action<string> report)
        {
            string target = GetSkillPath(projectPath);
            string marker = Path.Combine(target, OwnershipFile);
            if (!Directory.Exists(target) || !CanChange(target, marker, report))
            {
                return false;
            }

            foreach (string file in Files)
            {
                File.Delete(Path.Combine(target, file));
            }

            File.Delete(marker);
            foreach (string directory in new[] { "agents", "references", "scripts", "" })
            {
                string path = Path.Combine(target, directory);
                if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
                {
                    Directory.Delete(path);
                }
            }

            return true;
        }

        private static bool CanChange(string target, string marker, Action<string> report, string[] current = null,
            string[] desired = null)
        {
            string[] ownership = File.Exists(marker) ? File.ReadAllLines(marker) : Array.Empty<string>();
            string[][] hashes = ownership.Skip(1).Select(line => line.Split(' ')).ToArray();
            if ((ownership.Length != Files.Length + 1 && ownership.Length != Files.Length) || ownership[0] != PackageName ||
                hashes.Any(row => row.Length > 2 || row.Any(hash => hash.Length != 64 || !hash.All(Uri.IsHexDigit))))
            {
                report?.Invoke($"Project skill at {target} has no valid package ownership record; preserving it.");
                return false;
            }

            for (int i = 0; i < Files.Length; i++)
            {
                string path = Path.Combine(target, Files[i]);
                if (!File.Exists(path)) continue;
                string actual = Hash(File.ReadAllBytes(path));
                // Older installers could stop after replacing an owned file but before updating
                // its marker. An exact match to the incoming bytes needs no replacement.
                if (i >= hashes.Length || (!hashes[i].Contains(actual) && (desired == null || desired[i] != actual)))
                {
                    report?.Invoke($"Project skill file {path} was modified; preserving the entire skill.");
                    return false;
                }
                if (current != null) current[i] = actual;
            }

            return true;
        }

        internal static string GetSkillPath(string projectPath)
        {
            string root = ProjectIdentity.ForFileIO(ProjectIdentity.NormalizePath(projectPath));
            if (!new[] { "Assets", "Packages", "ProjectSettings" }
                .All(directory => Directory.Exists(Path.Combine(root, directory))))
            {
                throw new IOException($"Not a Unity project: {root}");
            }

            string target = Path.Combine(root, ".agents", "skills", SkillName);
            // A project-local path must not redirect writes into a global skill directory.
            foreach (string file in Files.Concat(new[] { OwnershipFile }))
            {
                string current = Path.Combine(target, file);
                while (current != root)
                {
                    if ((File.Exists(current) || Directory.Exists(current)) &&
                        (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new IOException($"Project skill path contains a symbolic link or junction: {current}");
                    }

                    current = Path.GetDirectoryName(current);
                }
            }

            return target;
        }

        private static string Hash(byte[] content)
        {
            using (SHA256 algorithm = SHA256.Create())
            {
                return BitConverter.ToString(algorithm.ComputeHash(content)).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
