using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Android;

namespace Slothsoft.SnowGlobe.Map {
    static class MapLocation {
        public enum Status { Found, Disabled, Unavailable }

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

        // Convert only the selected point. Keep the raster on the grid the server returned.
        public static Fix Native(double east, double north, int epsg) {
            if (epsg == 25833) {
                return new Fix(Status.Found, east, north);
            }
            if (epsg != 25832) {
                throw new ArgumentOutOfRangeException(nameof(epsg));
            }
            // Invert the same UTM 33N series used for the map by Newton iteration.
            double latitude = north / 111111;
            double longitude = 15;
            const double delta = 0.00001;
            for (int i = 0; i < 6; i++) {
                var p = Project(latitude, longitude, 0);
                double dx = east - p.east, dy = north - p.north;
                if (Math.Abs(dx) + Math.Abs(dy) < 0.0001) {
                    return Project(latitude, longitude, 0, 9);
                }
                var a = Project(latitude + delta, longitude, 0);
                var b = Project(latitude, longitude + delta, 0);
                double ax = a.east - p.east, ay = a.north - p.north;
                double bx = b.east - p.east, by = b.north - p.north;
                double scale = delta / (ax * by - ay * bx);
                latitude += (dx * by - dy * bx) * scale;
                longitude += (dy * ax - dx * ay) * scale;
            }
            throw new ArgumentOutOfRangeException(nameof(north));
        }

        // Standard transverse Mercator series on GRS80.
        // Validate the fix itself. Only the terrain server knows which tiles exist.
        public static Fix Project(double latitude, double longitude, double accuracy) => Project(latitude, longitude, accuracy, 15);

        static Fix Project(double latitude, double longitude, double accuracy, int meridian) {
            if (!(latitude >= -90 && latitude <= 90 && longitude >= -180 && longitude <= 180)) {
                return new Fix(Status.Unavailable);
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
            double x = cos * (longitude - meridian) * Math.PI / 180;
            double x2 = x * x;
            double m = a * ((1 - e2 / 4 - 3 * e4 / 64 - 5 * e6 / 256) * phi
                - (3 * e2 / 8 + 3 * e4 / 32 + 45 * e6 / 1024) * Math.Sin(2 * phi)
                + (15 * e4 / 256 + 45 * e6 / 1024) * Math.Sin(4 * phi)
                - 35 * e6 / 3072 * Math.Sin(6 * phi));
            double east = 500000 + k * n * x * (1 + x2 * ((1 - t + c) / 6
                + x2 * (5 - 18 * t + t * t + 72 * c - 58 * ep2) / 120));
            double north = k * (m + n * tan * x2 * (0.5 + x2 * ((5 - t + 9 * c + 4 * c * c) / 24
                + x2 * (61 - 58 * t + t * t + 600 * c - 330 * ep2) / 720)));
            return new Fix(Status.Found, east, north, accuracy);
        }
    }
}
