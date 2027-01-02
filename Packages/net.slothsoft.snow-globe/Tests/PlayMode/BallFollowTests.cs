using System.Collections;
using NUnit.Framework;
using Slothsoft.SnowGlobe.Map;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slothsoft.SnowGlobe.Tests.PlayMode {
    sealed class BallFollowTests {
        BallFollow follow;
        GameObject slope;

        [UnityTest]
        public IEnumerator DropsDownhillAndWaitsForGroundWithoutLosingMomentum() {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);
            follow = Object.FindFirstObjectByType<BallFollow>();
            slope = new GameObject("Test slope");
            slope.transform.rotation = Quaternion.Euler(0, 0, -20);
            var box = slope.AddComponent<BoxCollider>();
            box.center = Vector3.down;
            box.size = new Vector3(200, 2, 200);
            Physics.SyncTransforms();

            Assert.That(follow.Drop(Vector3.zero, 1), Is.True);
            var ball = Object.FindFirstObjectByType<Rigidbody>();
            Assert.That(ball.position, Is.EqualTo(Vector3.up * 5));
            Assert.That(ball.GetComponent<SphereCollider>().bounds.size.x, Is.EqualTo(1).Within(0.001));
            Assert.That(follow.transform.forward.x, Is.GreaterThan(0.7f));

            yield return new WaitForSeconds(1.5f);
            Assert.That(ball.linearVelocity.x, Is.GreaterThan(1));
            Assert.That(ball.angularVelocity.magnitude, Is.GreaterThan(1));
            var camera = Camera.main;
            var frame = camera.WorldToViewportPoint(ball.transform.position);
            Assert.That(frame.z, Is.Positive);
            Assert.That(frame.x, Is.InRange(0.42f, 0.58f));
            Assert.That(frame.y, Is.InRange(0.2f, 0.5f));
            Assert.That(camera.transform.position.x, Is.LessThan(ball.position.x));

            box.enabled = false;
            yield return new WaitForFixedUpdate();
            Assert.That(ball.isKinematic, Is.True);
            box.enabled = true;
            yield return new WaitForFixedUpdate();
            Assert.That(ball.isKinematic, Is.False);
            Assert.That(ball.linearVelocity.x, Is.GreaterThan(1));
            follow.Stop();
            yield return null;
            Assert.That(ball == null, Is.True);
        }

        [UnityTearDown]
        public IEnumerator Unload() {
            if (follow != null) {
                follow.Stop();
            }
            Object.Destroy(slope);
            yield return SceneManager.UnloadSceneAsync("MainMenu");
        }
    }
}
