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
            var centre = MapLocation.FromNative(x, z, epsg);
            Assert.That(centre.east, Is.EqualTo(east).Within(0.02));
            Assert.That(centre.north, Is.EqualTo(north).Within(0.02));
            var moved = MapLocation.FromNative(fix.east + 753.875, fix.north - 912.25, epsg);
            var again = MapLocation.Native(moved.east, moved.north, epsg);
            Assert.That(again.east, Is.EqualTo(fix.east + 753.875).Within(0.001));
            Assert.That(again.north, Is.EqualTo(fix.north - 912.25).Within(0.001));
        }

        [TestCase(16)]
        [TestCase(840)]
        [TestCase(20400)]
        public void FlightMatchesMapScaleAndFinishesAtTheComposedShot(float height) {
            var ball = new Vector3(824, 120, -362);
            var follow = new Pose(ball + new Vector3(3, 5, 6), Quaternion.Euler(35, -153, 0));
            var start = new MapFlight(0, height, 4, 60, ball, follow);
            Assert.That(start.scale, Is.EqualTo(1).Within(0.001));
            Assert.That(start.opacity, Is.EqualTo(1));
            Assert.That(start.pose.position.y - ball.y, Is.EqualTo(height / (2 * Mathf.Tan(Mathf.PI / 6))).Within(0.01));
            Assert.That(Quaternion.Angle(start.pose.rotation, Quaternion.Euler(90, 4, 0)), Is.LessThan(0.1));
            var end = new MapFlight(1, height, 4, 60, ball, follow);
            Assert.That(end.opacity, Is.Zero);
            Assert.That(end.marker, Is.Zero);
            Assert.That(Vector3.Distance(end.pose.position, follow.position), Is.LessThan(0.001));
            Assert.That(Quaternion.Angle(end.pose.rotation, follow.rotation), Is.LessThan(0.1));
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
