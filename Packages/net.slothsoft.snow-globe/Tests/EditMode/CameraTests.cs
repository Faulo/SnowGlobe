using NUnit.Framework;
using Slothsoft.SnowGlobe.Map;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class CameraTests {
        // Independent UTM conversions from the GDAL worker.
        [TestCase(245248, 5336960, 25832, 691630.01179, 5334496.36299)]
        [TestCase(363904, 5441536, 25832, 801737.09743, 5448099.38804)]
        [TestCase(355500.25, 5587125.5, 25833, 355500.25, 5587125.5)]
        public void MapCentreKeepsItsNativePosition(double east, double north, int epsg, double x, double z) {
            var fix = MapLocation.Native(east, north, epsg);
            Assert.That(fix.east, Is.EqualTo(x).Within(0.02));
            Assert.That(fix.north, Is.EqualTo(z).Within(0.02));
        }

        [Test]
        public void ABlockedOrbitStopsAtTheFirstRidgeEvenWithAClearEndpoint() {
            var ridge = new GameObject("Test ridge") { layer = 31 };
            try {
                var pivot = new Vector3(1000, 12, 1000);
                ridge.transform.position = pivot + Vector3.forward * 10;
                ridge.AddComponent<BoxCollider>().size = new Vector3(20, 10, 2);
                Physics.SyncTransforms();
                float Distance(Vector3 direction, float zoom) => GroundView.CameraDistance(pivot, direction, zoom, 0.1f, 1 << 31);
                Assert.That(Distance(Vector3.forward, 100), Is.InRange(8.87f, 8.91f));
                Assert.That(Distance(Vector3.forward, 5), Is.EqualTo(5));
                Assert.That(Distance(Vector3.back, 100), Is.EqualTo(100));
                Assert.That(Distance(Vector3.up, 100), Is.EqualTo(100));
                Assert.That(Distance(Vector3.down, 100), Is.EqualTo(2));
            } finally {
                Object.DestroyImmediate(ridge);
            }
        }
    }
}
