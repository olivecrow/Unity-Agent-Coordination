using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

[assembly: InternalsVisibleTo("Olivecrow.UnityAgentCoordination.Editor")]

namespace Olivecrow.UnityAgentCoordination
{
    internal static class ProjectIdentity
    {
        private static bool IsWindows => Environment.OSVersion.Platform == PlatformID.Win32NT;

        internal static string NormalizePath(string projectPath)
        {
            string full = IsWindows ? NormalizeWindowsPath(projectPath) : Path.GetFullPath(projectPath);
            string root = Path.GetPathRoot(full);
            return full.Length > root.Length
                ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                : full;
        }

        internal static bool TryNormalizeAbsolutePath(string projectPath, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(projectPath)) return false;
            try
            {
                if (!IsAbsolutePath(projectPath)) return false;
                normalized = NormalizePath(projectPath);
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException ||
                exception is IOException || exception is SecurityException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }

        internal static bool PathsEqual(string left, string right)
            => string.Equals(left, right, StringComparison.Ordinal);

        internal static string LockName(string normalizedPath)
        {
            string path = IsWindows ? normalizedPath.ToLowerInvariant() : normalizedPath;
            using (SHA256 hash = SHA256.Create())
            {
                string id = string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(path)).Take(16)
                    .Select(value => value.ToString("x2")));
                return (IsWindows ? "Local\\" : "") + "OlivecrowUnityEditorTickets_" + id;
            }
        }

        private static bool IsAbsolutePath(string path)
        {
            if (!IsWindows) return path.StartsWith("/", StringComparison.Ordinal);
            path = StripExtendedPrefix(path.Replace('/', '\\'));
            if (path.StartsWith(@"\\", StringComparison.Ordinal))
            {
                int serverEnd = path.IndexOf('\\', 2);
                return serverEnd > 2 && serverEnd + 1 < path.Length && path[serverEnd + 1] != '\\';
            }
            return path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && path[2] == '\\';
        }

        // Unity Mono can trim Unicode whitespace from every component in Path.GetFullPath.
        // Resolve the caller's spelling with Windows before using managed file APIs.
        private static string NormalizeWindowsPath(string path)
        {
            path = StripExtendedPrefix(path.Replace('/', '\\'));
            if (path.StartsWith(@"\\.\", StringComparison.Ordinal) || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ||
                path.IndexOfAny(new[] { '*', '?', '<', '>', '|', '"' }) >= 0 ||
                path.Split('\\').Any(part => part != "." && part != ".." &&
                    (part.EndsWith(" ", StringComparison.Ordinal) || part.EndsWith(".", StringComparison.Ordinal))))
                throw new ArgumentException("Invalid Windows project path.", nameof(path));

            string full = ReadWindowsPath(buffer => GetFullPathNameW(path, buffer.Capacity, buffer, IntPtr.Zero));
            using (var handle = CreateFileW(full, 0, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero,
                FileMode.Open, FileFlagBackupSemantics, IntPtr.Zero))
            {
                if (handle.IsInvalid)
                {
                    int error = Marshal.GetLastWin32Error();
                    // The standalone store also supports a not-yet-created project directory.
                    if (error == 2 || error == 3) return full;
                    throw new IOException("Cannot identify project directory: " + new Win32Exception(error).Message);
                }
                return StripExtendedPrefix(ReadWindowsPath(buffer =>
                    GetFinalPathNameByHandleW(handle, buffer, buffer.Capacity, 0)));
            }
        }

        internal static string ForFileIO(string normalizedPath)
        {
            if (!IsWindows || PathsEqual(Path.GetFullPath(normalizedPath), normalizedPath)) return normalizedPath;
            string shortPath = ReadWindowsPath(buffer => GetShortPathNameW(normalizedPath, buffer, buffer.Capacity));
            string managed = Path.GetFullPath(shortPath);
            if (PathsEqual(NormalizePath(managed), normalizedPath)) return managed;
            throw new IOException("This Unity runtime cannot address the project directory without changing its name.");
        }

        private static string StripExtendedPrefix(string path)
        {
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + path.Substring(8);
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal) && path.Length >= 7 && path[5] == ':' && path[6] == '\\')
                return path.Substring(4);
            return path;
        }

        private static string ReadWindowsPath(Func<StringBuilder, int> read)
        {
            var buffer = new StringBuilder(260);
            int length = read(buffer);
            if (length >= buffer.Capacity)
            {
                buffer.EnsureCapacity(length + 1);
                length = read(buffer);
            }
            if (length == 0 || length >= buffer.Capacity)
                throw new IOException("Cannot resolve project path: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
            return buffer.ToString();
        }

        private const int FileFlagBackupSemantics = 0x02000000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern int GetFullPathNameW(string path, int size, StringBuilder result, IntPtr filePart);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string path, int access, FileShare share, IntPtr security,
            FileMode mode, int flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern int GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder result, int size, int flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern int GetShortPathNameW(string path, StringBuilder result, int size);
    }
}
