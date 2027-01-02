using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using Slothsoft.SnowGlobe.Map;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class GroundPatchTests {
        const int SIZE = GroundPatch.SIZE;

        static byte[] Window(bool gap = false) {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(0x31484753);
            writer.Write(25832);
            writer.Write(691456);
            writer.Write(5334272);
            // The western halo and diagonal neighbour need wider steps than the SW tile.
            for (int i = 0; i < 16; i++) {
                writer.Write(i == 5 ? 500.1f : 490.2f);
                writer.Write(i switch {
                    4 => 920f,
                    5 => 519f,
                    6 => 580f,
                    10 => 770f,
                    _ => 540f
                });
            }
            for (int z = 0; z <= 2 * SIZE; z++) {
                for (int x = 0; x <= 2 * SIZE; x++) {
                    writer.Write(gap && x == 3 && z == 7 ? -9999f : 503.005859375f + (x + z) % 8);
                }
            }
            return stream.ToArray();
        }

        [Test]
        public void ReturningToTheMapIncludesTheSampleCentreAndTravelBeyondThePatch() {
            var patch = new GroundPatch(Window());
            var point = patch.MapPoint(820.125f, -743.875f);
            var native = MapLocation.Native(point.east, point.north, patch.epsg);
            Assert.That(native.east, Is.EqualTo(691456 + 256.5 + 820.125).Within(0.001));
            Assert.That(native.north, Is.EqualTo(5334272 + 256.5 - 743.875).Within(0.001));
        }

        [Test]
        public void SharedVerticesMatchAfterUnityStoresFourDifferentVerticalRanges() {
            var patch = new GroundPatch(Window());
            var data = new TerrainData[4];
            var offsets = new float[4];
            float Y(int i, int x, int z) => offsets[i] + data[i].GetHeight(x, z);
            try {
                for (int i = 0; i < 4; i++) {
                    var tile = patch.Build(i % 2, i / 2);
                    offsets[i] = tile.bottom;
                    data[i] = new TerrainData {
                        heightmapResolution = SIZE + 1,
                        size = new Vector3(SIZE, tile.height, SIZE)
                    };
                    data[i].SetHeights(0, 0, tile.heights);
                }
                Assert.That(offsets[0], Is.Not.EqualTo(offsets[1]));
                Assert.That(data[0].size.y, Is.LessThan(data[1].size.y));
                for (int i = 0; i <= SIZE; i++) {
                    Assert.That(Y(0, SIZE, i), Is.EqualTo(Y(1, 0, i)));
                    Assert.That(Y(2, SIZE, i), Is.EqualTo(Y(3, 0, i)));
                    Assert.That(Y(0, i, SIZE), Is.EqualTo(Y(2, i, 0)));
                    Assert.That(Y(1, i, SIZE), Is.EqualTo(Y(3, i, 0)));
                }
                Assert.That(Y(0, 0, 8), Is.EqualTo(503f), "Western halo");
                Assert.That(Y(0, SIZE, SIZE), Is.EqualTo(503f), "Diagonal neighbour");
                Assert.That(Y(0, SIZE, 8), Is.EqualTo(503.0078125f), "Halfway between steps");
                Assert.That(Y(0, 4, 4), Is.EqualTo(patch.centreHeight), "Interior retains the finer step");
            } finally {
                foreach (var item in data) {
                    Object.DestroyImmediate(item);
                }
            }
        }

        [Test]
        public void MissingVertexCutsOnlyTheFourTouchingQuads() {
            var patch = new GroundPatch(Window(true));
            var solid = patch.Build(0, 0).solid;
            int holes = 0;
            foreach (bool value in solid) {
                if (!value) {
                    holes++;
                }
            }
            Assert.That(holes, Is.EqualTo(4));
            Assert.That(solid[6, 2] || solid[6, 3] || solid[7, 2] || solid[7, 3], Is.False);
            Assert.That(patch.Build(1, 0).solid, Is.Null);
        }

        [Test]
        public void RejectsMalformedWindows() {
            Assert.Throws<InvalidDataException>(() => new GroundPatch(new byte[8]));
            var bytes = Window();
            BitConverter.GetBytes(float.NaN).CopyTo(bytes, 144);
            Assert.Throws<InvalidDataException>(() => new GroundPatch(bytes));
            bytes[0] = 0;
            Assert.Throws<InvalidDataException>(() => new GroundPatch(bytes));
        }

        [Test]
        public async Task ReopeningUsesOriginalNativeSamplesAndImageOffline() {
            string root = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            try {
                var view = new MapViewport { east = 245254, north = 5336905 };
                string key = MapStore.GroundKey(view);
                Assert.That(key, Is.EqualTo("245248_5336960"));
                byte[] original = Window();
                byte[] image = { 255, 216, 1, 255, 217 };
                var store = new MapStore(root, default, (url, _) =>
                    Task.FromResult(url.EndsWith("layer=ground") ? original : image));
                await store.Ground(key, default);
                await store.GroundImage(key, default);
                var offline = new MapStore(root, default, (_, _) => throw new IOException("Offline"));
                var patch = await offline.Ground(key, default);
                Assert.That(patch.epsg, Is.EqualTo(25832));
                Assert.That(patch.west, Is.EqualTo(691456));
                Assert.That(patch.south, Is.EqualTo(5334272));
                Assert.That(patch.centreHeight, Is.EqualTo(503.005859375f));
                Assert.That(await offline.GroundImage(key, default), Is.EqualTo(image));
                Assert.That(File.ReadAllBytes(Path.Combine(root, "SGH1", key + ".bin")), Is.EqualTo(original));
            } finally {
                if (Directory.Exists(root)) {
                    Directory.Delete(root, true);
                }
            }
        }

        static byte[] Display(int size, int x, int z) {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(0x314C4753);
            writer.Write(25832);
            writer.Write(691712 + x * size - size / 2);
            writer.Write(5334528 + z * size - size / 2);
            writer.Write(size);
            int profile = size == 512 ? 513 : 385;
            for (int i = 0; i < 129 * 129 + 4 * profile; i++) {
                writer.Write(501.125f);
            }
            return stream.ToArray();
        }

        [TestCase(1, 0)]
        [TestCase(-1, 0)]
        [TestCase(0, 1)]
        [TestCase(0, -1)]
        public void HorizonFollowsEveryVertexOnItsFinerSide(int x, int z) {
            var patch = new GroundPatch(Window());
            foreach (int size in new[] { 512, 1536 }) {
                var tile = new HorizonTile(patch, size, x, z);
                var bytes = Display(size, x, z);
                int count = 0;
                float Boundary(int east, int north, float height) {
                    Assert.That(x == 0 ? north : east, Is.EqualTo(256 * (x + z)));
                    Assert.That(height, Is.EqualTo(1.125f));
                    count++;
                    return 1.25f;
                }
                var mesh = tile.Build(bytes, 500, Boundary);
                try {
                    int extra = size == 512 ? 384 : 256;
                    Assert.That(count, Is.EqualTo(size == 512 ? 513 : 0));
                    Assert.That(mesh.vertexCount, Is.EqualTo(129 * 129 + extra));
                    Assert.That(mesh.triangles.Length, Is.EqualTo(3 * (128 * 128 * 2 + extra)));
                    Assert.That(mesh.bounds.max.y, Is.EqualTo(size == 512 ? 1.25f : 1.125f));
                    Assert.That(Array.TrueForAll(mesh.normals, n => n.y > 0), Is.True);
                    Assert.That(new HorizonTile(patch, size, -x, -z).Valid(bytes), Is.False);
                } finally {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        [Test]
        public async Task CachedHorizonIsAddressedByNativeFootprint() {
            string root = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            try {
                var tile = new HorizonTile(new GroundPatch(Window()), 512, 1, 0);
                byte[] original = Display(512, 1, 0);
                byte[] jpeg = { 255, 216, 1, 255, 217 };
                var store = new MapStore(root, default, (url, _) => {
                    Assert.That(url, Does.EndWith("size=512&offset=1_0"));
                    return Task.FromResult(url.Contains("horizon-image") ? jpeg : original);
                });
                await store.Horizon("245248_5336960", tile, false, default);
                await store.Horizon("245248_5336960", tile, true, default);
                var offline = new MapStore(root, default, (_, _) => throw new IOException("Offline"));
                Assert.That(await offline.Horizon("another", tile, false, default), Is.EqualTo(original));
                Assert.That(await offline.Horizon("another", tile, true, default), Is.EqualTo(jpeg));
            } finally {
                if (Directory.Exists(root)) {
                    Directory.Delete(root, true);
                }
            }
        }
    }
}
