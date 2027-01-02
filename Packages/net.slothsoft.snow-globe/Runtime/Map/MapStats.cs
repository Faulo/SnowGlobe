using System.Collections.Generic;
using UnityEngine.Networking;

namespace Slothsoft.SnowGlobe.Map {
    // Lives on the menu so reopening the map preserves this launch's network total.
    sealed class MapStats {
        readonly List<UnityWebRequest> active = new();
        ulong completed;

        public void Begin(UnityWebRequest request) => active.Add(request);

        public void End(UnityWebRequest request) {
            active.Remove(request);
            completed += request.downloadedBytes;
        }

        public ulong bytes {
            get {
                ulong total = completed;
                foreach (var request in active) {
                    total += request.downloadedBytes;
                }
                return total;
            }
        }

        public struct Window {
            const double MB = 1000000;
            readonly double time;
            readonly int frame;
            readonly ulong bytes;

            public Window(double time, int frame, ulong bytes) {
                this.time = time;
                this.frame = frame;
                this.bytes = bytes;
            }

            public double megabytes => bytes / MB;
            public double FramesPerSecond(Window previous) => time > previous.time ? (frame - previous.frame) / (time - previous.time) : 0;
            public double MegabytesPerSecond(Window previous) => time > previous.time && bytes > previous.bytes
                ? (bytes - previous.bytes) / MB / (time - previous.time) : 0;
        }
    }
}
