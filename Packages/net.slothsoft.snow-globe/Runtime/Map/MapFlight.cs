using UnityEngine;

namespace Slothsoft.SnowGlobe.Map {
    // One reversible path. The map and the perspective camera share a scale at the ball.
    readonly struct MapFlight {
        public readonly Pose pose;
        public readonly float scale;
        public readonly float opacity;
        public readonly float marker;

        public MapFlight(float progress, float height, float north, float fov, Vector3 ball, Pose follow) {
            var offset = ball - follow.position;
            float end = Mathf.Max(0.01f, offset.magnitude);
            float start = Mathf.Max(end, height / (2 * Mathf.Tan(fov * Mathf.Deg2Rad * 0.5f)));
            float travel = Mathf.SmoothStep(0, 1, progress);
            float distance = end * Mathf.Pow(start / end, 1 - travel);
            // At overview scales keep the billboard until the camera is inside the terrain window.
            float fade = Mathf.Clamp(Mathf.Log(start / 300) / Mathf.Log(Mathf.Max(1.01f, start / end)), 0.06f, 0.5f);
            float turn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(fade + 0.18f, 1, travel));
            opacity = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(fade, fade + 0.2f, travel));
            marker = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(fade, fade + 0.32f, travel));
            scale = start / distance;

            // Orbit around the frozen ball. Restore Cinemachine's off-centre framing as we tilt.
            var aim = Quaternion.LookRotation(offset, Vector3.up);
            var angles = aim.eulerAngles;
            var orbit = Quaternion.Euler(Mathf.LerpAngle(90, angles.x, turn), Mathf.LerpAngle(north, angles.y, turn), 0);
            var framing = Quaternion.Inverse(aim) * follow.rotation;
            pose = new Pose(ball - orbit * Vector3.forward * distance,
                orbit * Quaternion.Slerp(Quaternion.identity, framing, turn));
        }
    }
}
