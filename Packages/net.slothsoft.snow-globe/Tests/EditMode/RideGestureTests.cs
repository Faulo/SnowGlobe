using NUnit.Framework;
using Slothsoft.SnowGlobe.Player;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class RideGestureTests {
        [TestCase(-0.15f, -1)]
        [TestCase(-0.03f, -0.5f)]
        [TestCase(0, 0)]
        [TestCase(0.06f, 1)]
        public void OnlyTheUpwardStrokeAimsTheLeap(float dx, float lateral) {
            var input = new RideGesture();
            input.Begin(new Vector2(0, 0.4f), 0);
            Assert.That(input.Move(new Vector2(0.2f, 0.4f), 20).strength, Is.Zero);
            input.Move(new Vector2(0.2f + dx, 0.38f), 30);
            var snap = input.Move(new Vector2(0.2f + dx, 0.34f), 50);
            Assert.That(snap.strength, Is.Positive);
            Assert.That(snap.lateral, Is.EqualTo(lateral).Within(0.001f));
        }

        [Test]
        public void SidewaysMotionCannotSteerOrStrengthenAJump() {
            var input = new RideGesture();
            RideGesture.Snap Jump(float x) {
                input.Begin(new Vector2(0, 0.2f), 0);
                input.Move(new Vector2(0, 0.4f), 100);
                return input.Move(new Vector2(x, 0.34f), 150);
            }
            var snap = Jump(0.2f);
            Assert.That(snap.jump, Is.True);
            Assert.That(snap.lateral, Is.Zero);
            Assert.That(snap.strength, Is.EqualTo(Jump(0).strength));
        }

        [TestCase(0.00f, false)]
        [TestCase(0.08f, false)]
        [TestCase(0.09f, true)]
        [TestCase(0.15f, true)]
        public void TakeoffUsesDepthAtTheStartOfTheFlick(float pull, bool jump) {
            var input = new RideGesture();
            input.Begin(new Vector2(0, 0.4f), 0);
            input.Move(new Vector2(0, 0.4f + pull), 100);
            Assert.That(input.Move(new Vector2(0, 0.38f + pull), 110).strength, Is.Zero);
            var snap = input.Move(new Vector2(0, 0.34f + pull), 130);
            Assert.That(snap.strength, Is.Positive);
            Assert.That(snap.jump, Is.EqualTo(jump));
            Assert.That(input.Move(new Vector2(0, 0.15f), 150).strength, Is.Zero);
        }

        [Test]
        public void CrouchIsProportionalAndSlowReleaseDoesNotLaunch() {
            var input = new RideGesture();
            input.Begin(new Vector2(0, 0.2f), 0);
            input.Move(new Vector2(0, 0.29f), 100);
            Assert.That(input.crouch, Is.EqualTo(0.5f).Within(0.001));
            input.Move(new Vector2(0, 0.5f), 200);
            Assert.That(input.crouch, Is.EqualTo(1));
            for (int i = 1; i <= 30; i++) {
                Assert.That(input.Move(new Vector2(0, 0.5f - 0.01f * i), 200 + 20 * i).strength, Is.Zero);
            }
            Assert.That(input.crouch, Is.EqualTo(0).Within(0.001));
            Assert.That(input.Move(new Vector2(0, 0.19f), 805).strength, Is.Zero, "A short twitch cannot launch.");
            Assert.That(input.Move(new Vector2(0, 0.13f), 905).strength, Is.Zero, "Below snap speed.");
            Assert.That(input.Move(new Vector2(0, 0.05f), 935).jump, Is.False);
        }

        [TestCase(0f)]
        [TestCase(0.16f)]
        public void FasterSnapsAreStrongerAndBounded(float pull) {
            var input = new RideGesture();
            float Strength(int duration) {
                input.Begin(new Vector2(0, 0.4f), 0);
                input.Move(new Vector2(0, 0.4f + pull), 100);
                return input.Move(new Vector2(0, 0.34f + pull), 100 + duration).strength;
            }
            Assert.That(Strength(75), Is.Positive.And.LessThan(Strength(40)));
            Assert.That(Strength(40), Is.LessThan(Strength(20)));
            Assert.That(Strength(5), Is.EqualTo(1));
        }

        [Test]
        public void StationaryHoldDoesNotWeakenTheNextFlick() {
            var input = new RideGesture();
            input.Begin(new Vector2(0, 0.2f), 0);
            input.Move(new Vector2(0, 0.4f), 250);
            var snap = input.Move(new Vector2(0, 0.3f), 5000);
            Assert.That(snap.jump, Is.True);
            Assert.That(snap.strength, Is.EqualTo(1));
        }
    }
}
