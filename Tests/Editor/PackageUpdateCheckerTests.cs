using NUnit.Framework;
using Olivecrow.UnityAgentCoordination.Editor;

namespace Olivecrow.UnityAgentCoordination.Tests
{
    public sealed class PackageUpdateCheckerTests
    {
        [Test]
        public void ParsesValidGitHubLatestReleasePayloadWithExtraFields()
        {
            const string json = "{"
                + "\"id\":123456,"
                + "\"tag_name\":\"v0.8.1\","
                + "\"name\":\"Unity Agent Coordination v0.8.1\","
                + "\"draft\":false,"
                + "\"prerelease\":false,"
                + "\"html_url\":\"https://github.com/olivecrow/Unity-Agent-Coordination/releases/tag/v0.8.1\","
                + "\"assets\":[]"
                + "}";

            Assert.That(PackageUpdateChecker.TryParseLatestReleaseJson(json, out PackageReleaseInfo release), Is.True);
            Assert.That(release.TagName, Is.EqualTo("v0.8.1"));
            Assert.That(release.Version, Is.EqualTo("0.8.1"));
            Assert.That(release.GitPackageUrl, Is.EqualTo("https://github.com/olivecrow/Unity-Agent-Coordination.git#v0.8.1"));
            Assert.That(release.ReleaseUrl, Is.EqualTo("https://github.com/olivecrow/Unity-Agent-Coordination/releases/tag/v0.8.1"));
        }

        [Test]
        public void RejectsDraftPrereleaseMalformedAndInvalidTagPayloads()
        {
            string[] invalid =
            {
                null,
                "",
                "[]",
                "{",
                "{}",
                "{\"tag_name\":\"v0.9.0\",\"draft\":true,\"prerelease\":false}",
                "{\"tag_name\":\"v0.9.0\",\"draft\":false,\"prerelease\":true}",
                "{\"tag_name\":\"v0.9.0-rc.1\",\"draft\":false,\"prerelease\":false}",
                "{\"tag_name\":\"v0.9\",\"draft\":false,\"prerelease\":false}",
                "{\"tag_name\":\"v01.0.0\",\"draft\":false,\"prerelease\":false}",
                "{\"tag_name\":\"v0.9.0;rm -rf\",\"draft\":false,\"prerelease\":false}"
            };

            foreach (string payload in invalid)
            {
                Assert.That(PackageUpdateChecker.TryParseLatestReleaseJson(payload, out PackageReleaseInfo release), Is.False, payload);
                Assert.That(release, Is.Null, payload);
            }
        }

        [Test]
        public void FallsBackToTrustedRepositoryTagUrlWhenHtmlUrlIsUntrusted()
        {
            const string json = "{"
                + "\"tag_name\":\"v0.9.0\","
                + "\"draft\":false,"
                + "\"prerelease\":false,"
                + "\"html_url\":\"https://evil.example.com/phishing\""
                + "}";

            Assert.That(PackageUpdateChecker.TryParseLatestReleaseJson(json, out PackageReleaseInfo release), Is.True);
            Assert.That(release.ReleaseUrl, Is.EqualTo("https://github.com/olivecrow/Unity-Agent-Coordination/releases/tag/v0.9.0"));
        }

        [Test]
        public void SemVerComparisonDetectsOnlyNewerVersions()
        {
            Assert.That(PackageUpdateChecker.TryParseLatestReleaseJson(
                "{\"tag_name\":\"v0.8.10\",\"draft\":false,\"prerelease\":false}", out PackageReleaseInfo latest), Is.True);

            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.0", latest), Is.True);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.9", latest), Is.True);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("v0.8.9", latest), Is.True);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.10-rc.1", latest), Is.True);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.9+build.42", latest), Is.True);

            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.10", latest), Is.False);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.10+local", latest), Is.False);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.11", latest), Is.False);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.9.0", latest), Is.False);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("1.0.0", latest), Is.False);

            Assert.That(PackageUpdateChecker.IsUpdateAvailable(null, latest), Is.False);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("", latest), Is.False);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("invalid", latest), Is.False);
            Assert.That(PackageUpdateChecker.IsUpdateAvailable("0.8.0", null), Is.False);
        }

        [Test]
        public void FormatVersionDisplayHandlesPrefixAndMissingValues()
        {
            Assert.That(PackageUpdateChecker.FormatVersionDisplay("0.8.0"), Is.EqualTo("v0.8.0"));
            Assert.That(PackageUpdateChecker.FormatVersionDisplay("v0.8.0"), Is.EqualTo("v0.8.0"));
            Assert.That(PackageUpdateChecker.FormatVersionDisplay("V0.8.0"), Is.EqualTo("v0.8.0"));
            Assert.That(PackageUpdateChecker.FormatVersionDisplay(""), Is.EqualTo("Unknown"));
            Assert.That(PackageUpdateChecker.FormatVersionDisplay(null), Is.EqualTo("Unknown"));
        }
    }
}
