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

        IEnumerator LoadFlatRun() {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);
            follow = Object.FindFirstObjectByType<BallFollow>();
            slope = new GameObject("Flat run");
            var box = slope.AddComponent<BoxCollider>();
            box.center = Vector3.down;
            box.size = new Vector3(200, 2, 200);
            Physics.SyncTransforms();
            follow.Spawn();
            Assert.That(follow.Prepare(Vector3.zero, 1), Is.True);
            follow.Resume();
        }

        [UnityTest]
        public IEnumerator DiagonalLeapsSpinInTheDirectionOfTheBoost() {
            yield return LoadFlatRun();
            var ball = Object.FindFirstObjectByType<Rigidbody>();
            var rider = follow.controller;
            float previousSpin = 0;
            foreach (int side in new[] { -1, 1 }) {
                ball.position = Vector3.up * 0.501f;
                ball.linearVelocity = Vector3.forward;
                rider.Press(new Vector2(0, 0.5f), 0);
                rider.Drag(new Vector2(side * 0.06f, 0.44f), side < 0 ? 70 : 20);
                if (side < 0) {
                    rider.Lift();
                }
                yield return new WaitForFixedUpdate();
                var boost = ball.linearVelocity - Vector3.forward;
                Assert.That(boost.x * side, Is.Positive);
                Assert.That(boost.z, Is.EqualTo(boost.x * side).Within(0.05f));
                var spin = ball.angularVelocity;
                Assert.That(spin.x, Is.EqualTo(2 * boost.z).Within(0.05f));
                Assert.That(spin.z, Is.EqualTo(-2 * boost.x).Within(0.05f));
                Assert.That(spin.magnitude, Is.GreaterThan(previousSpin));
                previousSpin = spin.magnitude;
            }
            yield return new WaitForSeconds(0.5f);
            Assert.That(ball.freezeRotation, Is.True, "Still holding after landing");
            rider.Lift();
            Assert.That(ball.freezeRotation, Is.False);
        }

        [UnityTest]
        public IEnumerator SlideSquashAndTakeOffWithoutChangingTheCollider() {
            yield return LoadFlatRun();
            var ball = Object.FindFirstObjectByType<Rigidbody>();
            var sphere = ball.GetComponent<SphereCollider>();
            var material = sphere.sharedMaterial;
            var rider = follow.controller;
            rider.Press(new Vector2(0, 0.6f), 0);
            rider.Drag(new Vector2(0, 0.4f), 50);
            rider.Lift();
            yield return new WaitForFixedUpdate();
            Assert.That(ball.linearVelocity.z, Is.Zero, "No midair leap");

            ball.position = Vector3.up * 0.501f;
            ball.linearVelocity = Vector3.forward;
            ball.angularVelocity = Vector3.right * 2;
            rider.Press(new Vector2(0, 0.3f), 500);
            Assert.That(ball.freezeRotation, Is.True);
            Assert.That(ball.angularVelocity, Is.EqualTo(Vector3.zero));
            float grip = sphere.sharedMaterial.dynamicFriction;
            rider.Drag(new Vector2(0, 0.5f), 750);
            Assert.That(sphere.sharedMaterial.dynamicFriction, Is.LessThan(grip));
            yield return new WaitForSeconds(0.15f);
            Assert.That(sphere.bounds.size.y, Is.EqualTo(1).Within(0.001));
            // The rotated mesh's bounding box overestimates the sphere's actual height.
            var mesh = ball.GetComponentInChildren<MeshFilter>();
            var bounds = new Bounds(mesh.transform.position, Vector3.zero);
            foreach (var vertex in mesh.sharedMesh.vertices) {
                bounds.Encapsulate(mesh.transform.TransformPoint(vertex));
            }
            Assert.That(bounds.size.y, Is.EqualTo(0.55f).Within(0.01));
            Assert.That(bounds.min.y, Is.EqualTo(sphere.bounds.min.y).Within(0.01));
            AssertShape(mesh, false);
            rider.Drag(new Vector2(0, 0.32f), 800);
            rider.Lift();
            Assert.That(ball.freezeRotation, Is.False);
            Assert.That(sphere.sharedMaterial, Is.SameAs(material));
            yield return new WaitForFixedUpdate();
            Assert.That(ball.linearVelocity.y, Is.GreaterThan(5), "Jump survives finger release");
            Assert.That(ball.linearVelocity.z, Is.InRange(0.5f, 1.1f));
            yield return new WaitForSeconds(0.15f);
            AssertShape(mesh, true);
            Assert.That(sphere.bounds.size.y, Is.EqualTo(1).Within(0.001));
            yield return new WaitForSeconds(0.55f);
            Assert.That(mesh.transform.parent.localScale, Is.EqualTo(Vector3.one));

            ball.position = Vector3.up * 0.501f;
            ball.linearVelocity = Vector3.zero;
            rider.Press(new Vector2(0, 0.4f), 1000);
            rider.Drag(new Vector2(0, 0.25f), 1050);
            yield return new WaitForFixedUpdate();
            Assert.That(ball.linearVelocity.z, Is.GreaterThan(3), "Leap follows heading from rest");
            Assert.That(ball.linearVelocity.y, Is.InRange(1f, 2f));
            Assert.That(ball.angularVelocity.x, Is.GreaterThan(7.5f));
            follow.Suspend();
            Assert.That(ball.freezeRotation, Is.False);
            Assert.That(sphere.sharedMaterial, Is.SameAs(material));
        }

        static void AssertShape(MeshFilter mesh, bool stretched) {
            var scale = mesh.transform.parent.localScale;
            Assert.That(scale.y, stretched ? Is.GreaterThan(1.1f) : Is.LessThan(1f));
            Assert.That(scale.x, Is.EqualTo(scale.z));
            Assert.That(scale.x * scale.y * scale.z, Is.EqualTo(1).Within(0.001f));
        }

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

            follow.Spawn();
            Assert.That(follow.Prepare(Vector3.zero, 1), Is.True);
            var ball = Object.FindFirstObjectByType<Rigidbody>();
            yield return new WaitForFixedUpdate();
            Assert.That(ball.isKinematic, Is.True);
            Assert.That(ball.position, Is.EqualTo(Vector3.up * 5));
            Assert.That(ball.GetComponent<SphereCollider>().bounds.size.x, Is.EqualTo(1).Within(0.001));
            Assert.That(follow.transform.forward.x, Is.GreaterThan(0.7f));

            follow.Resume();
            yield return new WaitForSeconds(1.5f);
            Assert.That(ball.linearVelocity.x, Is.GreaterThan(1));
            Assert.That(ball.angularVelocity.magnitude, Is.GreaterThan(1));
            var camera = Camera.main;
            var frame = camera.WorldToViewportPoint(ball.transform.position);
            Assert.That(frame.z, Is.Positive);
            Assert.That(frame.x, Is.InRange(0.42f, 0.58f));
            Assert.That(frame.y, Is.InRange(0.2f, 0.5f));
            Assert.That(camera.transform.position.x, Is.LessThan(ball.position.x));

            var velocity = ball.linearVelocity;
            var spin = ball.angularVelocity;
            var position = ball.position;
            follow.Suspend();
            follow.StopCamera();
            yield return new WaitForFixedUpdate();
            Assert.That(ball.position, Is.EqualTo(position));
            Assert.That(ball.isKinematic, Is.True);
            follow.StartCamera();
            follow.Resume();
            Assert.That(ball.linearVelocity, Is.EqualTo(velocity));
            Assert.That(ball.angularVelocity, Is.EqualTo(spin));

            box.enabled = false;
            yield return new WaitForFixedUpdate();
            Assert.That(ball.isKinematic, Is.True);
            box.enabled = true;
            yield return new WaitForFixedUpdate();
            Assert.That(ball.isKinematic, Is.False);
            Assert.That(ball.linearVelocity.x, Is.GreaterThan(1));
            follow.Suspend();
            Assert.That(follow.Prepare(Vector3.forward, 1), Is.True);
            follow.Resume();
            Assert.That(ball.position, Is.EqualTo(Vector3.forward + Vector3.up * 5));
            Assert.That(ball.linearVelocity, Is.EqualTo(Vector3.zero));
            Assert.That(ball.angularVelocity, Is.EqualTo(Vector3.zero));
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
