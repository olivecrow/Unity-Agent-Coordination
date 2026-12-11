using System;
using System.Globalization;
using System.Runtime.Serialization;

namespace Olivecrow.UnityAgentCoordination.Editor
{
    internal sealed class PackageReleaseInfo
    {
        internal PackageReleaseInfo(string tagName, string version, string gitPackageUrl, string releaseUrl)
        {
            TagName = tagName;
            Version = version;
            GitPackageUrl = gitPackageUrl;
            ReleaseUrl = releaseUrl;
        }

        internal string TagName { get; }
        internal string Version { get; }
        internal string GitPackageUrl { get; }
        internal string ReleaseUrl { get; }
    }

    internal static class PackageUpdateChecker
    {
        internal const string RepositoryUrlPrefix = "https://github.com/olivecrow/Unity-Agent-Coordination/";
        internal const string RepositoryGitUrl = "https://github.com/olivecrow/Unity-Agent-Coordination.git";
        internal const string ReleasesPageUrl = "https://github.com/olivecrow/Unity-Agent-Coordination/releases";
        internal const string LatestReleaseApiUrl = "https://api.github.com/repos/olivecrow/Unity-Agent-Coordination/releases/latest";

        [DataContract]
        private sealed class GitHubReleasePayload
        {
            [DataMember(Name = "tag_name")] public string TagName { get; set; }
            [DataMember(Name = "html_url")] public string HtmlUrl { get; set; }
            [DataMember(Name = "draft")] public bool Draft { get; set; }
            [DataMember(Name = "prerelease")] public bool Prerelease { get; set; }
        }

        private readonly struct SemVer : IComparable<SemVer>
        {
            internal SemVer(int major, int minor, int patch, string prerelease)
            {
                Major = major;
                Minor = minor;
                Patch = patch;
                Prerelease = prerelease;
            }

            internal int Major { get; }
            internal int Minor { get; }
            internal int Patch { get; }
            internal string Prerelease { get; }
            internal string CoreString => $"{Major}.{Minor}.{Patch}";

            public int CompareTo(SemVer other)
            {
                int cmp = Major.CompareTo(other.Major);
                if (cmp != 0) return cmp;
                cmp = Minor.CompareTo(other.Minor);
                if (cmp != 0) return cmp;
                cmp = Patch.CompareTo(other.Patch);
                if (cmp != 0) return cmp;

                bool thisPre = !string.IsNullOrEmpty(Prerelease);
                bool otherPre = !string.IsNullOrEmpty(other.Prerelease);
                if (!thisPre && !otherPre) return 0;
                if (!thisPre) return 1;
                if (!otherPre) return -1;

                string[] left = Prerelease.Split('.');
                string[] right = other.Prerelease.Split('.');
                int count = Math.Min(left.Length, right.Length);
                for (int i = 0; i < count; i++)
                {
                    bool leftNum = int.TryParse(left[i], NumberStyles.None, CultureInfo.InvariantCulture, out int lVal);
                    bool rightNum = int.TryParse(right[i], NumberStyles.None, CultureInfo.InvariantCulture, out int rVal);
                    if (leftNum && rightNum)
                    {
                        cmp = lVal.CompareTo(rVal);
                        if (cmp != 0) return cmp;
                    }
                    else if (leftNum != rightNum)
                    {
                        return leftNum ? -1 : 1;
                    }
                    else
                    {
                        cmp = string.CompareOrdinal(left[i], right[i]);
                        if (cmp != 0) return cmp;
                    }
                }

                return left.Length.CompareTo(right.Length);
            }
        }

        internal static bool TryParseLatestReleaseJson(string json, out PackageReleaseInfo release)
        {
            release = null;
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                return false;

            GitHubReleasePayload payload;
            try
            {
                payload = QueueJson.Deserialize<GitHubReleasePayload>(json);
            }
            catch (SerializationException)
            {
                return false;
            }

            if (payload == null || payload.Draft || payload.Prerelease || string.IsNullOrWhiteSpace(payload.TagName))
                return false;

            string rawTag = payload.TagName.Trim();
            if (!TryParseSemVer(rawTag, allowPrereleaseOrBuild: false, out SemVer parsed))
                return false;

            string releaseUrl = IsTrustedReleaseUrl(payload.HtmlUrl)
                ? payload.HtmlUrl.Trim()
                : $"{ReleasesPageUrl}/tag/{rawTag}";

            release = new PackageReleaseInfo(
                tagName: rawTag,
                version: parsed.CoreString,
                gitPackageUrl: $"{RepositoryGitUrl}#{rawTag}",
                releaseUrl: releaseUrl);
            return true;
        }

        internal static bool IsUpdateAvailable(string installedVersion, PackageReleaseInfo latest)
        {
            if (latest == null) return false;
            if (!TryParseSemVer(installedVersion, allowPrereleaseOrBuild: true, out SemVer installed)) return false;
            if (!TryParseSemVer(latest.Version, allowPrereleaseOrBuild: false, out SemVer candidate)) return false;
            return candidate.CompareTo(installed) > 0;
        }

        internal static string FormatVersionDisplay(string version)
        {
            if (string.IsNullOrWhiteSpace(version)) return "Unknown";
            string trimmed = version.Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                return "v" + trimmed.Substring(1);
            return "v" + trimmed;
        }

        private static bool IsTrustedReleaseUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string trimmed = url.Trim();
            if (!trimmed.StartsWith(RepositoryUrlPrefix, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (char c in trimmed)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c)) return false;
            }
            return true;
        }

        private static bool TryParseSemVer(string input, bool allowPrereleaseOrBuild, out SemVer version)
        {
            version = default(SemVer);
            if (string.IsNullOrWhiteSpace(input)) return false;
            string text = input.Trim();
            if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(1);

            int plusIndex = text.IndexOf('+');
            if (plusIndex >= 0)
            {
                if (!allowPrereleaseOrBuild || plusIndex == text.Length - 1) return false;
                text = text.Substring(0, plusIndex);
            }

            string prerelease = null;
            int dashIndex = text.IndexOf('-');
            if (dashIndex >= 0)
            {
                if (!allowPrereleaseOrBuild || dashIndex == text.Length - 1) return false;
                prerelease = text.Substring(dashIndex + 1);
                if (prerelease.StartsWith(".", StringComparison.Ordinal) || prerelease.EndsWith(".", StringComparison.Ordinal) ||
                    prerelease.Contains(".."))
                    return false;
                text = text.Substring(0, dashIndex);
            }

            string[] parts = text.Split('.');
            if (parts.Length != 3) return false;
            if (!TryParseNumericPart(parts[0], out int major) ||
                !TryParseNumericPart(parts[1], out int minor) ||
                !TryParseNumericPart(parts[2], out int patch))
                return false;

            version = new SemVer(major, minor, patch, prerelease);
            return true;
        }

        private static bool TryParseNumericPart(string part, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(part)) return false;
            if (part.Length > 1 && part[0] == '0') return false;
            return int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }
}
