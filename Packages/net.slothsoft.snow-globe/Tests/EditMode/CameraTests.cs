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

        [TestCase(0, 0, 0)]
        [TestCase(1, 0, 90)]
        [TestCase(-1, 1, -45)]
        [TestCase(0, -1, 180)]
        public void StartsFacingDownhillAndIgnoresBounces(float x, float z, float yaw) {
            var heading = new BallFollow.Heading(new Vector3(x, 2, z).normalized);
            var initial = heading.rotation;
            Assert.That(Mathf.DeltaAngle(initial.eulerAngles.y, yaw), Is.EqualTo(0).Within(0.01));
            heading.Track(new Vector3(0.1f, 20, -0.1f), null, 0.1f);
            Assert.That(Quaternion.Angle(heading.rotation, initial), Is.LessThan(0.1));
        }

        [Test]
        public void SmoothlyTurnsToFollowHorizontalMotionAndKeepsHeadingAtRest() {
            var heading = new BallFollow.Heading(Vector3.up);
            var motion = new Vector3(8, -4, 0);
            heading.Track(motion, null, 0);
            heading.Track(motion, Vector3.up, 0.1f);
            Assert.That(heading.rotation.eulerAngles.y, Is.InRange(0.01f, 30f));
            for (int i = 0; i < 180; i++) {
                heading.Track(motion, Vector3.up, 1f / 60);
            }
            heading.Track(Vector3.zero, Vector3.up, 1);
            Assert.That(heading.rotation.eulerAngles.y, Is.EqualTo(90).Within(0.1));
        }
    }
}
