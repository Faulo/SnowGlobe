using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Slothsoft.SnowGlobe.Map;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class MapTests {
        const string CATALOG = "{\"version\":1,\"tileSize\":250,\"blocks\":[{\"block\":\"354_5586\",\"revision\":\"0123456789abcdef\",\"tiles\":[{\"id\":\"355250_5587000\"},{\"id\":\"355500_5587000\"}]}]}";
        static readonly Vector2Int west = new(1421, 22348);
        static readonly Vector2Int east = new(1422, 22348);
        static readonly byte[] photo = { 255, 216, 1, 2, 255, 217 };
        string directory;
        int requests;

        [SetUp]
        public void SetUp() {
            directory = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            requests = 0;
        }

        [TearDown]
        public void TearDown() {
            if (Directory.Exists(directory)) {
                Directory.Delete(directory, true);
            }
        }

        Task<byte[]> Download(string url, CancellationToken token) {
            requests++;
            if (!url.Contains("&layer=")) {
                return Task.FromResult(Encoding.UTF8.GetBytes(CATALOG));
            }
            Assert.That(url, Does.EndWith("&layer=image&revision=0123456789abcdef"));
            return Task.FromResult(photo);
        }

        [Test]
        public async Task ReopeningCachedAreaNeedsNoNetworkEvenForMetadata() {
            var store = new MapStore(directory, default, Download);
            await Task.WhenAll(store.Photo(west, default), store.Photo(east, default));
            Assert.That(requests, Is.EqualTo(3));
            var offline = new MapStore(directory, default, (_, _) => throw new IOException("Offline"));
            Assert.That(await offline.Photo(west, default), Is.EqualTo(photo));
            Assert.That(await offline.Photo(east, default), Is.EqualTo(photo));
            Assert.That(await offline.Photo(east + Vector2Int.up, default), Is.Null);
            Assert.That(offline.downloads, Is.Zero);
        }

        [Test]
        public async Task PanningWithinABlockDownloadsOnlyTheMissingPhoto() {
            await new MapStore(directory, default, Download).Photo(west, default);
            requests = 0;
            var store = new MapStore(directory, default, Download);
            await store.Photo(east, default);
            Assert.That(requests, Is.EqualTo(1));
            File.WriteAllBytes(Path.Combine(directory, "354_5586", "0123456789abcdef", "355250_5587000.jpg"), new byte[] { 255 });
            Assert.That(await store.Photo(west, default), Is.EqualTo(photo));
            Assert.That(requests, Is.EqualTo(2));
        }

        [Test]
        public async Task RetryKeepsMetadataAndReplacesOnlyTheFailedImage() {
            bool offline = true;
            var store = new MapStore(directory, default, (url, token) => {
                if (offline && url.Contains("&layer=")) {
                    throw new IOException("Offline");
                }
                return Download(url, token);
            });
            try {
                await store.Photo(west, default);
                Assert.Fail("Expected an unavailable photo.");
            } catch (IOException) {
                Assert.That(Directory.GetFiles(directory, "*.jpg", SearchOption.AllDirectories), Is.Empty);
            }
            offline = false;
            store.Retry();
            Assert.That(await store.Photo(west, default), Is.EqualTo(photo));
            Assert.That(requests, Is.EqualTo(2));
            store.DiscardPhoto(west);
            Assert.That(await store.Photo(west, default), Is.EqualTo(photo));
            Assert.That(requests, Is.EqualTo(3));
        }

        [Test]
        public void ZoomKeepsThePointUnderTheFingersAndPanFollowsTheHand() {
            var view = new MapViewport();
            var size = new Vector2(420, 840);
            view.Move(size, new Vector2(310, 320), new Vector2(310, 320), 2);
            Assert.That(view.east, Is.EqualTo(355550));
            Assert.That(view.north, Is.EqualTo(5587175));
            view.Move(size, Vector2.zero, new Vector2(100, -100), 1);
            Assert.That(view.east, Is.EqualTo(355500));
            Assert.That(view.north, Is.EqualTo(5587125));
            Assert.That(view.span, Is.EqualTo(210));
        }

        [TestCase(390, 760)]
        [TestCase(1080, 2263)]
        [TestCase(1400, 480)]
        public void VisibleTilesMeetWithoutGaps(int width, int height) {
            var size = new Vector2(width, height);
            var view = new MapViewport();
            var rect = view.Bounds(west, size);
            Assert.That(rect.xMax, Is.EqualTo(view.Bounds(east, size).xMin));
            Assert.That(rect.yMin, Is.EqualTo(view.Bounds(west + Vector2Int.up, size).yMax));
            Assert.That(view.Visible(size).Contains(west), Is.True);
            Assert.That(view.Visible(size).Contains(east), Is.True);
        }
    }
}
