using System;
using NUnit.Framework;
using Slothsoft.SnowGlobe.Updates;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class BuildIndexTests {
        const string LINK = "http://daniel-schulz.slothsoft.net/slothsoft@daniel-schulz.slothsoft.net/api/build?branch=main&project=SnowGlobe&version=100";

        static string Entry(string version, string url = LINK, long size = 34132219) =>
            $"{{\"version\":\"{version}\",\"sizeBytes\":{size},\"downloadUrl\":\"{url}\"}}";

        static string Index(string main, string develop) => $"{{\"main\":[{main}],\"develop\":[{develop}]}}";

        [TestCase("main", 99, "main", "main/100")]
        [TestCase("main", 100, "main", null)]
        [TestCase("main", 101, "main", null)]
        [TestCase("main", 100, "develop", "develop/12")]
        [TestCase("develop", 12, "main", "main/100")]
        [TestCase("develop", 11, "develop", "develop/12")]
        [TestCase("develop", 12, "develop", null)]
        public void SelectsLatestWithinRequestedBranch(string installedBranch, int number, string requested, string expected) {
            string json = Index(string.Join(",", Entry("99"), Entry("100"), Entry("76"), Entry("abcdef")), Entry("12"));
            Assert.That(BuildIndex.TryFind(json, requested, installedBranch, number, out var offer), Is.True);
            Assert.That(offer?.identity, Is.EqualTo(expected));
        }

        [Test]
        public void UpgradesWebsiteLinkWithoutChangingPathOrQuery() {
            Assert.That(BuildIndex.TryFind(Index(Entry("100"), ""), "main", "main", 1, out var offer), Is.True);
            Assert.That(offer.url, Is.EqualTo(LINK.Replace("http:", "https:")));
            Assert.That(offer.sizeBytes, Is.EqualTo(34132219));
        }

        [Test]
        public void NeverFallsBackWhenBranchIsMissing() {
            Assert.That(BuildIndex.TryFind("{\"main\":[" + Entry("100") + "]}", "develop", "develop", 1, out _), Is.False);
        }

        [TestCase("0")]
        [TestCase("-2")]
        [TestCase("2147483648")]
        [TestCase("f379827af2a41253e2f4ad276e2e548f6c6aea1d")]
        [TestCase(" 12")]
        public void IgnoresNonBuildVersions(string version) {
            Assert.That(BuildIndex.TryFind(Index(Entry(version), Entry("33")), "main", "main", 1, out _), Is.False);
        }

        [TestCase("https://daniel-schulz.slothsoft.net.example.org/file")]
        [TestCase("https://user@daniel-schulz.slothsoft.net/file")]
        [TestCase("http://daniel-schulz.slothsoft.net:8080/file")]
        [TestCase("file:///download.apk")]
        [TestCase("/api/build")]
        public void RejectsUntrustedDownloads(string url) {
            string json = Index(Entry("100", url), "");
            Assert.Throws<FormatException>(() => BuildIndex.TryFind(json, "main", "main", 1, out _));
        }

        [Test]
        public void RejectsMissingSize() {
            string json = Index(Entry("100", size: 0), "");
            Assert.Throws<FormatException>(() => BuildIndex.TryFind(json, "main", "main", 1, out _));
        }
    }
}
