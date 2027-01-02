using System;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Player {
    // All distances use fractions of the play area height. Positive Y points down.
    [Serializable]
    sealed class RideGesture {
        [SerializeField, Range(0.05f, 0.4f)] private float fullCrouch = 0.18f;
        [SerializeField, Range(0, 1)] private float jumpThreshold = 0.5f;
        [SerializeField, Range(0.01f, 0.1f)] private float snapDistance = 0.045f;
        [SerializeField, Min(0.1f)] private float snapSpeed = 0.65f;
        [SerializeField, Min(0.1f)] private float maximumSpeed = 2.8f;

        public readonly struct Snap {
            public readonly bool jump;
            public readonly float strength;
            public readonly float lateral;
            public Snap(bool jump, float strength, float lateral) {
                this.jump = jump;
                this.strength = strength;
                this.lateral = lateral;
            }
        }

        float origin;
        Vector2 last;
        long lastTime;
        Vector2 travel;
        float duration;
        float startDepth;
        bool fired;

        public float crouch => Mathf.Clamp01((last.y - origin) / fullCrouch);

        public void Begin(Vector2 point, long milliseconds) {
            origin = point.y;
            last = point;
            lastTime = milliseconds;
            ResetStroke();
            fired = false;
        }

        void ResetStroke() {
            travel = Vector2.zero;
            duration = 0;
        }

        public Snap Move(Vector2 point, long milliseconds) {
            float depth = crouch;
            var delta = point - last;
            // A stationary finger may produce no events until the first frame of the flick.
            float elapsed = Mathf.Max((milliseconds - lastTime) * 0.001f, 0.001f);
            if (elapsed > 0.15f) {
                ResetStroke();
                elapsed = 1f / 30;
            }
            last = point;
            lastTime = milliseconds;
            if (fired) {
                return default;
            }
            if (-delta.y < snapSpeed * elapsed) {
                ResetStroke();
                return default;
            }
            if (duration == 0) {
                startDepth = depth;
            }
            travel += delta;
            duration += elapsed;
            float up = -travel.y;
            if (up < snapDistance) {
                return default;
            }
            fired = true;
            bool jump = startDepth >= jumpThreshold || Mathf.Approximately(startDepth, jumpThreshold);
            // Only the upward stroke steers. Limit the sideways component to a 45 degree diagonal.
            float side = jump ? 0 : Mathf.Clamp(travel.x, -up, up);
            float speed = new Vector2(side, up).magnitude / duration;
            float effort = Mathf.InverseLerp(snapSpeed, Mathf.Max(snapSpeed + 0.01f, maximumSpeed), speed);
            return new Snap(jump, Mathf.Lerp(0.25f, 1, effort), side / up);
        }
    }
}
