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
        bool leaptThisStep;
        bool jumping;
        float height = 1;

        void Awake() {
            body = GetComponent<Rigidbody>();
            sphere = GetComponent<SphereCollider>();
            original = body.constraints;
            rolling = sphere.sharedMaterial;
            sliding = Instantiate(rolling);
            sliding.frictionCombine = PhysicsMaterialCombine.Minimum;
        }

        void OnDestroy() => Destroy(sliding);

        public void Press(Vector2 point, long time) {
            gesture.Begin(point, time);
            held = true;
            LockRotation();
            SetGrip();
            sphere.sharedMaterial = sliding;
        }

        void LockRotation() {
            if (!body.isKinematic) {
                body.angularVelocity = Vector3.zero;
            }
            body.constraints = original | RigidbodyConstraints.FreezeRotation;
        }

        void OnCollisionEnter() {
            // The takeoff contact can arrive after Step. Only re-lock on a subsequent landing.
            if (held && !leaptThisStep && !body.freezeRotation) {
                LockRotation();
            }
        }

        public void Drag(Vector2 point, long time) {
            var snap = gesture.Move(point, time);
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
            jumping = false;
            height = 1;
            PoseBall();
        }

        // Consume once on the physics clock, even when the finger lifted between ticks.
        public void Step(Vector3 forward, int terrainMask) {
            leaptThisStep = false;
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
            jumping = snap.jump;
            if (jumping) {
                // Reach the requested vertical speed even on a steep descent.
                body.AddForce(Vector3.up * Mathf.Max(0, jumpSpeed * snap.strength - velocity.y), ForceMode.VelocityChange);
            } else {
                var along = Vector3.ProjectOnPlane(velocity, hit.normal);
                if (along.sqrMagnitude < 0.25f) {
                    along = Vector3.ProjectOnPlane(forward, hit.normal);
                }
                var right = Vector3.Cross(hit.normal, along);
                var direction = (along + right * snap.lateral).normalized;
                var boost = direction * (leapSpeed * snap.strength);
                body.AddForce(boost + hit.normal * (leapLift * snap.strength), ForceMode.VelocityChange);
                leaptThisStep = true;
                body.constraints = original;
                body.angularVelocity = Vector3.Cross(hit.normal, boost) / sphere.radius;
            }
        }

        void LateUpdate() {
            float target = held ? 1 - 0.45f * gesture.crouch : 1;
            if (jumping) {
                float rise = body.linearVelocity.y;
                jumping = rise > 0 && jumpSpeed > 0;
                if (jumping) {
                    target = 1 + 0.45f * Mathf.Clamp01(rise / jumpSpeed);
                }
            }
            if (height == 1 && target == 1) {
                return;
            }
            height = Mathf.MoveTowards(height, target, 10 * Time.deltaTime);
            PoseBall();
        }

        void PoseBall() {
            // Scale along world Y and keep X * Y * Z constant, independent of the stripes' rotation.
            float width = 1 / Mathf.Sqrt(height);
            var rotation = transform.rotation;
            squash.localRotation = Quaternion.Inverse(rotation);
            squash.localPosition = squash.localRotation * (Vector3.down * (sphere.radius * (1 - height)));
            squash.localScale = new Vector3(width, height, width);
            visual.localRotation = rotation;
        }
    }
}
