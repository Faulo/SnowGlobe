using System;
using NUnit.Framework;
using Slothsoft.SnowGlobe.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class LocationTrackerTests {
        string key;

        [SetUp]
        public void SetUp() => key = Guid.NewGuid().ToString("N");

        [TearDown]
        public void TearDown() => PlayerPrefs.DeleteKey(key);

        [Test]
        public void NoFixUntilAValidReadingArrives() {
            var tracker = new LocationTracker(key);
            Assert.That(tracker.latest, Is.Null);
            Assert.That(tracker.Update(null), Is.False);
            Assert.That(tracker.Update(Array.Empty<double>()), Is.False);
            Assert.That(tracker.Update(new[] { double.NaN, 13, 10, 1 }), Is.False);
            Assert.That(tracker.Update(new[] { 50.0, 13, -1, 2 }), Is.False);
            Assert.That(tracker.latest, Is.Null);
            Assert.That(PlayerPrefs.HasKey(key), Is.False);
        }

        [Test]
        public void MostRecentGoodFixSurvivesRestartWithoutExpiring() {
            var tracker = new LocationTracker(key);
            Assert.That(tracker.Update(new[] { 50.429, 12.954, 8, 1 }), Is.True);
            Assert.That(tracker.Update(new[] { 48.13715, 11.57612, 12, 2 }), Is.True);
            tracker.Stop();

            var restarted = new LocationTracker(key);
            Assert.That(restarted.Update(new[] { 50.429, 12.954, 1, 1 }), Is.False);
            Assert.That(restarted.Update(Array.Empty<double>()), Is.False);
            Assert.That(restarted.Update(new[] { 48.0, 181, 3, 3 }), Is.False);
            Assert.That(restarted.latest.Value.east, Is.EqualTo(245288.090).Within(0.01));
            Assert.That(restarted.latest.Value.north, Is.EqualTo(5337215.170).Within(0.01));
            Assert.That(restarted.latest.Value.accuracy, Is.EqualTo(12));
        }

        [Test]
        public void NewFixEnablesOnlyTheShortcutAndPreservesTheSelectedView() {
            var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Packages/net.slothsoft.snow-globe/Runtime/Menu/MainMenu.uxml");
            var root = asset.CloneTree();
            var locate = root.Q<Button>("locate");
            string saved = PlayerPrefs.GetString("SnowGlobe.Map.v1");
            var tracker = new LocationTracker(key);
            using (var map = new MapView(root, null, tracker.latest)) {
                Assert.That(locate.enabledSelf, Is.False);
                Assert.That(root.Q<Button>("terrain").enabledSelf, Is.True);
                tracker.Update(new[] { 50.429, 12.954, 8, 1700000000000 });
                map.SetLocation(tracker.latest);
                Assert.That(locate.enabledSelf, Is.True);
            }
            using var reopened = new MapView(root, null, new LocationTracker(key).latest);
            Assert.That(locate.enabledSelf, Is.True);
            Assert.That(PlayerPrefs.GetString("SnowGlobe.Map.v1"), Is.EqualTo(saved));
        }
    }
}
