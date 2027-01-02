using UnityEngine;

namespace Slothsoft.SnowGlobe.Player {
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    sealed class BallController : MonoBehaviour {
        [SerializeField] private RideGesture gesture = new();
        [SerializeField] private Transform squash;
        [SerializeField] private Transform visual;
        [SerializeField, Range(0, 1)] private float slideFriction = 0.12f;
        [SerializeField, Range(0, 1)] private float tuckFriction = 0.01f;
        [SerializeField, Min(0)] private float leapSpeed = 4;
        [SerializeField, Min(0)] private float leapLift = 1.8f;
        [SerializeField, Min(0)] private float jumpSpeed = 6;

        Rigidbody body;
        SphereCollider sphere;
        PhysicsMaterial rolling;
        PhysicsMaterial sliding;
        RigidbodyConstraints original;
        RideGesture.Snap pending;
        bool held;
        float compression;

        void Awake() {
            body = GetComponent<Rigidbody>();
            sphere = GetComponent<SphereCollider>();
            original = body.constraints;
            rolling = sphere.sharedMaterial;
            sliding = Instantiate(rolling);
            sliding.frictionCombine = PhysicsMaterialCombine.Minimum;
        }

        void OnDestroy() => Destroy(sliding);

        public void Press(float y, long time) {
            gesture.Begin(y, time);
            held = true;
            if (!body.isKinematic) {
                body.angularVelocity = Vector3.zero;
            }
            body.constraints = original | RigidbodyConstraints.FreezeRotation;
            SetGrip();
            sphere.sharedMaterial = sliding;
        }

        public void Drag(float y, long time) {
            var snap = gesture.Move(y, time);
            if (snap.strength > 0) {
                pending = snap;
            }
            SetGrip();
        }

        void SetGrip() {
            float friction = Mathf.Lerp(slideFriction, tuckFriction, gesture.crouch);
            sliding.dynamicFriction = sliding.staticFriction = friction;
        }

        public void Lift() {
            held = false;
            body.constraints = original;
            sphere.sharedMaterial = rolling;
        }

        public void Cancel() {
            if (held) {
                Lift();
            }
            pending = default;
            compression = 0;
            PoseBall();
        }

        // Consume once on the physics clock, even when the finger lifted between ticks.
        public void Step(Vector3 forward, int terrainMask) {
            var snap = pending;
            pending = default;
            if (snap.strength == 0 || body.isKinematic) {
                return;
            }
            const float skin = 0.05f;
            if (!Physics.SphereCast(body.position + Vector3.up * skin, sphere.radius - skin, Vector3.down,
                out var hit, 4 * skin, terrainMask, QueryTriggerInteraction.Ignore)) {
                return;
            }
            var velocity = body.linearVelocity;
            if (Vector3.Dot(velocity, hit.normal) > 1) {
                return;
            }
            if (snap.jump) {
                // Reach the requested vertical speed even on a steep descent.
                body.AddForce(Vector3.up * Mathf.Max(0, jumpSpeed * snap.strength - velocity.y), ForceMode.VelocityChange);
            } else {
                var along = Vector3.ProjectOnPlane(velocity, hit.normal);
                if (along.sqrMagnitude < 0.25f) {
                    along = Vector3.ProjectOnPlane(forward, hit.normal);
                }
                var boost = along.normalized * leapSpeed + hit.normal * leapLift;
                body.AddForce(boost * snap.strength, ForceMode.VelocityChange);
            }
        }

        void LateUpdate() {
            float target = held ? gesture.crouch : 0;
            if (compression == 0 && target == 0) {
                return;
            }
            compression = Mathf.MoveTowards(compression, target, 10 * Time.deltaTime);
            PoseBall();
        }

        void PoseBall() {
            // Compress in world Y regardless of the stripe orientation. Keep the collider round.
            float height = 1 - 0.45f * compression;
            float width = 1 / Mathf.Sqrt(height);
            var rotation = transform.rotation;
            squash.localRotation = Quaternion.Inverse(rotation);
            squash.localPosition = squash.localRotation * (Vector3.down * (sphere.radius * (1 - height)));
            squash.localScale = new Vector3(width, height, width);
            visual.localRotation = rotation;
        }
    }
}
