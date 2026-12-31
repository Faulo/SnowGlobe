using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Android;

namespace Slothsoft.SnowGlobe.Map {
    static class MapLocation {
        public enum Status { Found, Disabled, Unavailable, Outside }

        public readonly struct Fix {
            public readonly Status status;
            public readonly double east;
            public readonly double north;
            public readonly double accuracy;

            public Fix(Status status, double east = 0, double north = 0, double accuracy = 0) {
                this.status = status;
                this.east = east;
                this.north = north;
                this.accuracy = accuracy;
            }
        }

        public static async Task<bool> RequestPermission(CancellationToken token) {
            if (Permission.HasUserAuthorizedPermission(Permission.CoarseLocation)) {
                return true;
            }
            var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = token.Register(() => answer.TrySetCanceled());
            var callbacks = new PermissionCallbacks();
            // Precise access may be refused while approximate access is granted.
            callbacks.PermissionGranted += _ => answer.TrySetResult(true);
            callbacks.PermissionDenied += permission => {
                if (permission == Permission.CoarseLocation) {
                    answer.TrySetResult(false);
                }
            };
            Permission.RequestUserPermissions(new[] { Permission.CoarseLocation, Permission.FineLocation }, callbacks);
            return await answer.Task;
        }

        public static async Task<Fix> Locate(CancellationToken token) {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var request = new AndroidJavaObject("net.slothsoft.snowglobe.MapLocation", activity);
            // Cancel immediately on pause, even if Unity suspends the async continuation.
            using var registration = token.Register(() => request.Call("cancel"));
            try {
                for (int i = 0; i < 300; i++) {
                    await Task.Delay(100, token);
                    var result = request.Call<double[]>("getResult");
                    if (result.Length == 3) {
                        return Project(result[0], result[1], result[2]);
                    }
                    if (result.Length == 1) {
                        return new Fix(result[0] < 0 ? Status.Disabled : Status.Unavailable);
                    }
                }
                return new Fix(Status.Unavailable);
            } finally {
                request.Call("cancel");
            }
        }

        // Standard transverse Mercator series for UTM zone 33N on GRS80.
        // For a phone fix in Saxony the WGS84/ETRS89 offset is below typical GPS uncertainty.
        public static Fix Project(double latitude, double longitude, double accuracy) {
            if (!(latitude >= 50 && latitude <= 52 && longitude >= 11 && longitude <= 16)) {
                return new Fix(Status.Outside);
            }
            const double a = 6378137;
            const double f = 1 / 298.257222101;
            const double e2 = f * (2 - f);
            const double e4 = e2 * e2;
            const double e6 = e4 * e2;
            const double ep2 = e2 / (1 - e2);
            const double k = 0.9996;
            double phi = latitude * Math.PI / 180;
            double cos = Math.Cos(phi);
            double sin = Math.Sin(phi);
            double tan = Math.Tan(phi);
            double t = tan * tan;
            double c = ep2 * cos * cos;
            double n = a / Math.Sqrt(1 - e2 * sin * sin);
            double x = cos * (longitude - 15) * Math.PI / 180;
            double x2 = x * x;
            double m = a * ((1 - e2 / 4 - 3 * e4 / 64 - 5 * e6 / 256) * phi
                - (3 * e2 / 8 + 3 * e4 / 32 + 45 * e6 / 1024) * Math.Sin(2 * phi)
                + (15 * e4 / 256 + 45 * e6 / 1024) * Math.Sin(4 * phi)
                - 35 * e6 / 3072 * Math.Sin(6 * phi));
            double east = 500000 + k * n * x * (1 + x2 * ((1 - t + c) / 6
                + x2 * (5 - 18 * t + t * t + 72 * c - 58 * ep2) / 120));
            double north = k * (m + n * tan * x2 * (0.5 + x2 * ((5 - t + 9 * c + 4 * c * c) / 24
                + x2 * (61 - 58 * t + t * t + 600 * c - 330 * ep2) / 720)));
            return east >= 278000 && east < 506000 && north >= 5560000 && north < 5730000
                ? new Fix(Status.Found, east, north, accuracy)
                : new Fix(Status.Outside);
        }
    }
}
