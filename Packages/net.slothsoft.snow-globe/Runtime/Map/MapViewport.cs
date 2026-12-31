using System;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Map {
    // All coordinates are EPSG:25833 metres. Keep the large northing out of float screen calculations.
    [Serializable]
    sealed class MapViewport {
        public const int TILE = 250;
        public const int MIN_SPAN = 8;
        public const int MAX_SPAN = 8500;
        public double east = 355500;
        public double north = 5587125;
        public float span = 420;

        public bool valid => double.IsFinite(east) && double.IsFinite(north)
            && span >= MIN_SPAN && span <= MAX_SPAN;

        // Keep roughly two or three 512 px photos across the short edge.
        public int tileSize => span switch {
            <= 240 => 100,
            <= 650 => TILE,
            <= 1300 => 500,
            <= 2600 => 1000,
            <= 5200 => 2000,
            _ => 4000
        };

        public int ScaleMetres(Vector2 size) {
            double target = MetresPerPoint(size) * Math.Min(120, size.x * 0.35);
            int unit = 1;
            while (unit < 1000 && unit * 10 <= target) {
                unit *= 10;
            }
            return unit * (target >= 5 * unit ? 5 : target >= 2 * unit ? 2 : 1);
        }

        // Limit the long edge as well so tall phones and wide Game views have bounded tile counts.
        public double MetresPerPoint(Vector2 size) => span / Math.Max(Math.Min(size.x, size.y), Math.Max(size.x, size.y) / 2.4);

        public void Move(Vector2 size, Vector2 from, Vector2 to, float zoom) {
            double before = MetresPerPoint(size);
            span = Mathf.Clamp(span / zoom, MIN_SPAN, MAX_SPAN);
            double after = MetresPerPoint(size);
            var centre = size * 0.5f;
            east += (from.x - centre.x) * before - (to.x - centre.x) * after;
            north += (to.y - centre.y) * after - (from.y - centre.y) * before;
        }

        public Vector2Int TileAt(double x, double y) => new((int)Math.Floor(x / tileSize), (int)Math.Floor(y / tileSize));

        // Limit the temporary view to the loaded rectangle until the requested
        // zoom-out can be drawn. Never stretch a photo beyond its actual footprint.
        public void Preview(MapViewport target, Vector2 size, RectInt? loaded) {
            east = target.east;
            north = target.north;
            span = target.span;
            if (loaded is not { } area) {
                return;
            }
            double units = MetresPerPoint(size);
            double fit = Math.Min(area.width / (double)size.x, area.height / (double)size.y);
            if (units > fit) {
                span = (float)(span * fit / units);
                units = fit;
            }
            double dx = units * size.x * 0.5;
            double dy = units * size.y * 0.5;
            east = Math.Max(area.xMin + dx, Math.Min(east, area.xMax - dx));
            north = Math.Max(area.yMin + dy, Math.Min(north, area.yMax - dy));
        }

        public RectInt Visible(Vector2 size) {
            double scale = MetresPerPoint(size);
            double dx = size.x * scale * 0.5;
            double dy = size.y * scale * 0.5;
            int left = (int)Math.Floor((east - dx) / tileSize);
            int bottom = (int)Math.Floor((north - dy) / tileSize);
            return new RectInt(left, bottom, (int)Math.Ceiling((east + dx) / tileSize) - left, (int)Math.Ceiling((north + dy) / tileSize) - bottom);
        }

        public Rect Bounds(Vector2Int tile, Vector2 size) => Bounds(tile, size, tileSize);

        public Rect Bounds(Vector2Int tile, Vector2 size, int grid) {
            double scale = MetresPerPoint(size);
            float X(int column) => (float)Math.Round(size.x * 0.5 + (column * grid - east) / scale);
            float Y(int row) => (float)Math.Round(size.y * 0.5 - (row * grid - north) / scale);
            return Rect.MinMaxRect(X(tile.x), Y(tile.y + 1), X(tile.x + 1), Y(tile.y));
        }
    }
}
