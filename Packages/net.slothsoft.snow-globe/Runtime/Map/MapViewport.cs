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

        public bool valid => east >= 200000 && east <= 582000 && north >= 5500000 && north <= 5802000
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
            east = Math.Clamp(east + (from.x - centre.x) * before - (to.x - centre.x) * after, 200000, 582000);
            north = Math.Clamp(north - (from.y - centre.y) * before + (to.y - centre.y) * after, 5500000, 5802000);
        }

        public RectInt Visible(Vector2 size) {
            double scale = MetresPerPoint(size);
            double dx = size.x * scale * 0.5;
            double dy = size.y * scale * 0.5;
            int left = (int)Math.Floor((east - dx) / tileSize);
            int bottom = (int)Math.Floor((north - dy) / tileSize);
            return new RectInt(left, bottom, (int)Math.Ceiling((east + dx) / tileSize) - left, (int)Math.Ceiling((north + dy) / tileSize) - bottom);
        }

        public Rect Bounds(Vector2Int tile, Vector2 size) {
            double scale = MetresPerPoint(size);
            float X(int column) => (float)Math.Round(size.x * 0.5 + (column * tileSize - east) / scale);
            float Y(int row) => (float)Math.Round(size.y * 0.5 - (row * tileSize - north) / scale);
            return Rect.MinMaxRect(X(tile.x), Y(tile.y + 1), X(tile.x + 1), Y(tile.y));
        }
    }
}
