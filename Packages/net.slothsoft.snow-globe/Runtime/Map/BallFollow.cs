using Unity.Cinemachine;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Map {
    // Update the non-spinning tracking target before the Cinemachine brain's LateUpdate.
    [DefaultExecutionOrder(-100)]
    sealed class BallFollow : MonoBehaviour {
        [SerializeField] private Rigidbody template;
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private CinemachineCamera followCamera;

        Rigidbody ball;
        Vector3 savedVelocity;
        Vector3 savedSpin;
        int terrainMask;
        Heading heading;

        public int ballLayer => template.gameObject.layer;

        public bool Drop(Vector3 ground, int mask) {
            var spawn = ground + Vector3.up * 5;
            if (!Physics.Raycast(spawn, Vector3.down, out var hit, 6, mask, QueryTriggerInteraction.Ignore)) {
                return false;
            }
            terrainMask = mask;
            heading = new Heading(hit.normal);
            transform.SetPositionAndRotation(spawn, heading.rotation);
            ball = Instantiate(template, spawn, Quaternion.identity);
            // A half-metre radius requires 40 rad/s at 20 m/s.
            ball.maxAngularVelocity = 150;
            ball.gameObject.SetActive(true);
            followCamera.PreviousStateIsValid = false;
            followCamera.gameObject.SetActive(true);
            brain.enabled = true;
            return true;
        }

        void FixedUpdate() {
            if (ball == null) {
                return;
            }
            // Hold at an unloaded edge, including the end of the available coverage.
            var velocity = ball.isKinematic ? savedVelocity : ball.linearVelocity;
            var next = ball.position + velocity * Time.fixedDeltaTime;
            bool supported = Physics.Raycast(next + Vector3.up * 5, Vector3.down, Mathf.Infinity, terrainMask, QueryTriggerInteraction.Ignore);
            if (!supported && !ball.isKinematic) {
                savedVelocity = velocity;
                savedSpin = ball.angularVelocity;
                ball.isKinematic = true;
            } else if (supported && ball.isKinematic) {
                ball.isKinematic = false;
                ball.linearVelocity = savedVelocity;
                ball.angularVelocity = savedSpin;
            }
        }

        void LateUpdate() {
            if (ball == null) {
                return;
            }
            // Read the interpolated position. Vertical velocity during a bounce must not tilt the camera.
            var position = ball.transform.position;
            Vector3? normal = Physics.Raycast(position, Vector3.down, out var hit, 1.5f, terrainMask, QueryTriggerInteraction.Ignore)
                ? hit.normal : null;
            heading.Track(ball.linearVelocity, normal, Time.deltaTime);
            transform.SetPositionAndRotation(position, heading.rotation);
        }

        public void Stop() {
            if (brain != null) {
                brain.enabled = false;
            }
            if (followCamera != null) {
                followCamera.gameObject.SetActive(false);
            }
            if (ball != null) {
                ball.gameObject.SetActive(false);
                Destroy(ball.gameObject);
                ball = null;
            }
        }

        internal struct Heading {
            float yaw;
            float pitch;
            float yawSpeed;
            float pitchSpeed;
            float targetYaw;
            float targetPitch;

            public Quaternion rotation => Quaternion.Euler(pitch, yaw, 0);

            public Heading(Vector3 normal) {
                // Gravity projected onto the tangent plane points down the fall line.
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal);
                downhill.y = 0;
                yaw = targetYaw = downhill.sqrMagnitude < 0.000001f ? 0 : Yaw(downhill);
                pitch = targetPitch = Pitch(normal, yaw);
                yawSpeed = pitchSpeed = 0;
            }

            static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            static float Pitch(Vector3 normal, float yaw) {
                var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                float slope = Mathf.Atan2(Vector3.Dot(normal, forward), normal.y) * Mathf.Rad2Deg;
                return Mathf.Clamp(14 + slope, 10, 65);
            }

            public void Track(Vector3 velocity, Vector3? normal, float deltaTime) {
                if (deltaTime <= 0) {
                    return;
                }
                velocity.y = 0;
                if (velocity.sqrMagnitude > 0.5f * 0.5f) {
                    targetYaw = Yaw(velocity);
                }
                yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawSpeed, 0.32f, 180, deltaTime);
                if (normal.HasValue) {
                    targetPitch = Pitch(normal.Value, yaw);
                }
                pitch = Mathf.SmoothDamp(pitch, targetPitch, ref pitchSpeed, 0.45f, 60, deltaTime);
            }
        }
    }
}
