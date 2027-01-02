using System;

namespace Slothsoft.SnowGlobe.Map {
    static class MapLocation {
        public enum Status { Found, Unavailable }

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

        // Convert only the selected point. Keep the raster on the grid the server returned.
        public static Fix Native(double east, double north, int epsg) => ConvertGrid(east, north, epsg, 15, 9);

        public static Fix FromNative(double east, double north, int epsg) => ConvertGrid(east, north, epsg, 9, 15);

        static Fix ConvertGrid(double east, double north, int epsg, int source, int destination) {
            if (epsg == 25833) {
                return new Fix(Status.Found, east, north);
            }
            if (epsg != 25832) {
                throw new ArgumentOutOfRangeException(nameof(epsg));
            }
            if (!TryGeographic(east, north, out double latitude, out double longitude, source)) {
                throw new ArgumentOutOfRangeException(nameof(north));
            }
            return Project(latitude, longitude, 0, destination);
        }

        // Invert the source UTM series by Newton iteration.
        public static bool TryGeographic(double east, double north, out double latitude, out double longitude, int source = 15) {
            latitude = north / 111111;
            longitude = source;
            const double delta = 0.00001;
            for (int i = 0; i < 6; i++) {
                var p = Project(latitude, longitude, 0, source);
                if (p.status != Status.Found) {
                    return false;
                }
                double dx = east - p.east, dy = north - p.north;
                if (Math.Abs(dx) + Math.Abs(dy) < 0.0001) {
                    return true;
                }
                var a = Project(latitude + delta, longitude, 0, source);
                var b = Project(latitude, longitude + delta, 0, source);
                double ax = a.east - p.east, ay = a.north - p.north;
                double bx = b.east - p.east, by = b.north - p.north;
                double scale = delta / (ax * by - ay * bx);
                latitude += (dx * by - dy * bx) * scale;
                longitude += (dy * ax - dx * ay) * scale;
            }
            return false;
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
