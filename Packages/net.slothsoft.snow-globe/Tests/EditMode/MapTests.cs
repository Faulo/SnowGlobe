using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Slothsoft.SnowGlobe.Map;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class MapTests {
        static readonly Vector2Int west = new(1421, 22348);
        static readonly Vector2Int east = new(1422, 22348);
        static readonly byte[] photo = { 255, 216, 1, 2, 255, 217 };
        string directory;
        int requests;

        [SetUp]
        public void SetUp() {
            directory = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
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
            Assert.That(url, Does.Contain("&layer=photo&size="));
            return Task.FromResult(photo);
        }

        [Test]
        public async Task ReopeningCachedAreaNeedsNoNetworkEvenForMetadata() {
            var store = new MapStore(directory, default, Download);
            await Task.WhenAll(store.Photo(west, 250, default), store.Photo(east, 250, default));
            Assert.That(requests, Is.EqualTo(2));
            var stats = new MapStats();
            var offline = new MapStore(directory, default, (_, _) => throw new IOException("Offline"), stats);
            Assert.That(await offline.Photo(west, 250, default), Is.EqualTo(photo));
            Assert.That(await offline.Photo(east, 250, default), Is.EqualTo(photo));
            Assert.That(offline.downloads, Is.Zero);
            Assert.That(stats.bytes, Is.Zero);
        }

        [Test]
        public void StatsUseElapsedSecondsAndDecimalMegabytes() {
            var first = new MapStats.Window(10, 300, 2250000);
            var active = new MapStats.Window(10.5, 330, 3000000);
            Assert.That(active.FramesPerSecond(first), Is.EqualTo(60));
            Assert.That(active.MegabytesPerSecond(first), Is.EqualTo(1.5));
            Assert.That(active.megabytes, Is.EqualTo(3));
            var idle = new MapStats.Window(11.25, 360, 3000000);
            Assert.That(idle.FramesPerSecond(active), Is.EqualTo(40));
            Assert.That(idle.MegabytesPerSecond(active), Is.Zero);
            Assert.That(idle.megabytes, Is.EqualTo(active.megabytes));
            Assert.That(idle.MegabytesPerSecond(idle), Is.Zero);
            Assert.That(idle.FramesPerSecond(idle), Is.Zero);
        }

        [Test]
        public async Task PanningWithinABlockDownloadsOnlyTheMissingPhoto() {
            await new MapStore(directory, default, Download).Photo(west, 250, default);
            requests = 0;
            var store = new MapStore(directory, default, Download);
            await store.Photo(east, 250, default);
            Assert.That(requests, Is.EqualTo(1));
            File.WriteAllBytes(Path.Combine(directory, "photos", "250", "355250", "355250_5587000.jpg"), new byte[] { 255 });
            Assert.That(await store.Photo(west, 250, default), Is.EqualTo(photo));
            Assert.That(requests, Is.EqualTo(2));
        }

        [Test]
        public async Task RetryReplacesOnlyTheFailedImage() {
            bool offline = true;
            var store = new MapStore(directory, default, (url, token) => {
                if (offline && url.Contains("&layer=")) {
                    throw new IOException("Offline");
                }
                return Download(url, token);
            });
            try {
                await store.Photo(west, 250, default);
                Assert.Fail("Expected an unavailable photo.");
            } catch (IOException) {
                Assert.That(Directory.GetFiles(directory, "*.jpg", SearchOption.AllDirectories), Is.Empty);
            }
            offline = false;
            Assert.That(await store.Photo(west, 250, default), Is.EqualTo(photo));
            Assert.That(requests, Is.EqualTo(1));
            store.DiscardPhoto(west, 250);
            Assert.That(await store.Photo(west, 250, default), Is.EqualTo(photo));
            Assert.That(requests, Is.EqualTo(2));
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

        [Test]
        public async Task LegacyPhotosAreReusedOnlyAtTheirOwnScale() {
            string legacy = Path.Combine(directory, "354_5586", "0123456789abcdef");
            Directory.CreateDirectory(legacy);
            File.WriteAllBytes(Path.Combine(legacy, "355500_5587000.jpg"), photo);
            var store = new MapStore(directory, default, Download);
            Assert.That(await store.Photo(east, 250, default), Is.EqualTo(photo));
            Assert.That(requests, Is.Zero);
            await store.Photo(east / 2, 500, default);
            Assert.That(requests, Is.EqualTo(1));
            var offline = new MapStore(directory, default, (_, _) => throw new IOException("Offline"));
            Assert.That(await offline.Photo(east / 2, 500, default), Is.EqualTo(photo));
        }

        [Test]
        public void ZoomReachesBothNewLimitsAndRestoresThem() {
            var view = new MapViewport();
            var size = new Vector2(390, 855);
            foreach (int span in new[] { 8, 8500 }) {
                view.Move(size, size / 2, size / 2, span == 8 ? 10000 : 0.0001f);
                Assert.That(view.span, Is.EqualTo(span));
                Assert.That(JsonUtility.FromJson<MapViewport>(JsonUtility.ToJson(view)).valid, Is.True);
                Assert.That(view.ScaleMetres(size), Is.EqualTo(span == 8 ? 2 : 2000));
            }
        }

        [Test]
        public void TileCountIsBoundedAtEveryScale() {
            var size = new Vector2(360, 900);
            var view = new MapViewport();
            for (int span = 8; span <= 8500; span++) {
                view.span = span;
                var visible = view.Visible(size);
                Assert.That(visible.width * visible.height, Is.InRange(1, 32));
                var tile = visible.min;
                Assert.That(view.Bounds(tile, size).xMax, Is.EqualTo(view.Bounds(tile + Vector2Int.right, size).xMin));
            }
        }

        // Independent reference values from GDAL EPSG:4326 -> EPSG:25833.
        [TestCase(50.429, 12.954, 354683.874, 5588331.036)]
        [TestCase(51.05, 13.74, 411682.850, 5656140.373)]
        [TestCase(51.34, 12.38, 317516.458, 5690894.280)]
        [TestCase(51.15, 15, 500000, 5666505.670)]
        [TestCase(48.13715, 11.57612, 245288.090, 5337215.170)]
        [TestCase(49.975, 9.15, 80656.551, 5552270.631)]
        [TestCase(47.421, 10.985, 197184.028, 5259768.756)]
        public void LocationMatchesTerrainGrid(double latitude, double longitude, double east, double north) {
            var fix = MapLocation.Project(latitude, longitude, 8);
            Assert.That(fix.status, Is.EqualTo(MapLocation.Status.Found));
            Assert.That(fix.east, Is.EqualTo(east).Within(0.01));
            Assert.That(fix.north, Is.EqualTo(north).Within(0.01));
            Assert.That(fix.accuracy, Is.EqualTo(8));
        }

        [TestCase(52.52, 13.405)]
        [TestCase(51.5, 11)]
        [TestCase(48.13715, 11.57612)]
        public void GeographicCoverageIsNotDecidedByTheClient(double latitude, double longitude) {
            var fix = MapLocation.Project(latitude, longitude, 12);
            Assert.That(fix.status, Is.EqualTo(MapLocation.Status.Found));
            Assert.That(MapLocation.TryGeographic(fix.east, fix.north, out double lat, out double lon), Is.True);
            Assert.That(lat, Is.EqualTo(latitude).Within(0.000001));
            Assert.That(lon, Is.EqualTo(longitude).Within(0.000001));
            var map = new MapViewport { east = fix.east, north = fix.north };
            map.Move(new Vector2(420, 840), Vector2.zero, Vector2.right, 1);
            Assert.That(map.east, Is.EqualTo(fix.east - 1));
            Assert.That(map.north, Is.EqualTo(fix.north));
            Assert.That(JsonUtility.FromJson<MapViewport>(JsonUtility.ToJson(map)).valid, Is.True);
        }

        [Test]
        public void InvalidCoordinatesRemainInvalid() {
            Assert.That(MapLocation.TryGeographic(350000, 50000000, out _, out _), Is.False);
            Assert.That(MapLocation.Project(double.NaN, 13, 12).status, Is.EqualTo(MapLocation.Status.Unavailable));
            Assert.That(new MapViewport { east = double.PositiveInfinity }.valid, Is.False);
        }

        [TestCase(8)]
        [TestCase(650)]
        [TestCase(8500)]
        public void PreviousGridFillsTheScreenWhileZoomLoads(int span) {
            var size = new Vector2(390, 844);
            var target = new MapViewport();
            var tiles = target.Visible(size);
            int grid = target.tileSize;
            var area = new RectInt(tiles.min * grid, tiles.size * grid);
            var preview = new MapViewport();
            target.Move(size, Vector2.zero, Vector2.zero, target.span / span);
            preview.Preview(target, size, area);
            var southwest = preview.Bounds(tiles.min, size, grid);
            var northeast = preview.Bounds(tiles.max - Vector2Int.one, size, grid);
            Assert.That(southwest.xMin, Is.LessThanOrEqualTo(0));
            Assert.That(southwest.yMax, Is.GreaterThanOrEqualTo(size.y));
            Assert.That(northeast.xMax, Is.GreaterThanOrEqualTo(size.x));
            Assert.That(northeast.yMin, Is.LessThanOrEqualTo(0));
            if (span == 8) {
                Assert.That(preview.span, Is.EqualTo(8));
            }
            preview.Preview(target, size, null);
            Assert.That(preview.span, Is.EqualTo(target.span));
            Assert.That(preview.east, Is.EqualTo(target.east));
            Assert.That(preview.north, Is.EqualTo(target.north));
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
