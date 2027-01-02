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
            public Snap(bool jump, float strength) {
                this.jump = jump;
                this.strength = strength;
            }
        }

        float origin;
        float last;
        long lastTime;
        float travel;
        float duration;
        float startDepth;
        bool fired;

        public float crouch => Mathf.Clamp01((last - origin) / fullCrouch);

        public void Begin(float y, long milliseconds) {
            origin = last = y;
            lastTime = milliseconds;
            travel = duration = 0;
            fired = false;
        }

        public Snap Move(float y, long milliseconds) {
            float depth = crouch;
            float up = last - y;
            // A stationary finger may produce no events until the first frame of the flick.
            float elapsed = Mathf.Max((milliseconds - lastTime) * 0.001f, 0.001f);
            if (elapsed > 0.15f) {
                travel = duration = 0;
                elapsed = 1f / 30;
            }
            last = y;
            lastTime = milliseconds;
            if (fired) {
                return default;
            }
            if (up < snapSpeed * elapsed) {
                travel = duration = 0;
                return default;
            }
            if (travel == 0) {
                startDepth = depth;
            }
            travel += up;
            duration += elapsed;
            if (travel < snapDistance) {
                return default;
            }
            fired = true;
            float speed = travel / duration;
            float effort = Mathf.InverseLerp(snapSpeed, Mathf.Max(snapSpeed + 0.01f, maximumSpeed), speed);
            bool jump = startDepth >= jumpThreshold || Mathf.Approximately(startDepth, jumpThreshold);
            return new Snap(jump, Mathf.Lerp(0.25f, 1, effort));
        }
    }
}
