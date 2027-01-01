using System;
using System.IO;

namespace Slothsoft.SnowGlobe.Map {
    // SGH1 is a window of original DGM1 cell centres. Only Unity's working copy is quantized.
    sealed class GroundPatch {
        public const int SIZE = 256;
        const int WIDTH = SIZE * 2 + 1;
        const int HEADER = 144;
        const float MISSING = -9999;

        readonly float[] samples = new float[WIDTH * WIDTH];
        readonly Range[] ranges = new Range[16];
        public readonly int epsg;
        public readonly int west;
        public readonly int south;
        public readonly float lowest;
        public readonly float highest;
        public readonly int focusX;
        public readonly int focusZ;

        readonly struct Range {
            public readonly float bottom;
            public readonly float step;

            public Range(float low, float high) {
                if (low == MISSING && high == MISSING) {
                    bottom = MISSING;
                    step = 0;
                    return;
                }
                if (!(low >= -1000 && high >= low && high <= 10000)) {
                    throw new InvalidDataException("Invalid elevation bounds.");
                }
                bottom = MathF.Floor(low);
                step = 1f / 1024;
                // Whole-metre origins and nested steps keep every coarser level representable.
                while (step * 32766 < high - bottom + 1) {
                    step *= 2;
                }
            }
        }

        public GroundPatch(byte[] bytes) {
            if (bytes.Length != HEADER + samples.Length * 4 || !BitConverter.IsLittleEndian
                || BitConverter.ToInt32(bytes, 0) != 0x31484753) {
                throw new InvalidDataException("Invalid SGH1 patch.");
            }
            epsg = BitConverter.ToInt32(bytes, 4);
            west = BitConverter.ToInt32(bytes, 8);
            south = BitConverter.ToInt32(bytes, 12);
            for (int i = 0; i < ranges.Length; i++) {
                ranges[i] = new Range(BitConverter.ToSingle(bytes, 16 + i * 8), BitConverter.ToSingle(bytes, 20 + i * 8));
            }
            Buffer.BlockCopy(bytes, HEADER, samples, 0, samples.Length * 4);
            lowest = float.PositiveInfinity;
            highest = float.NegativeInfinity;
            int best = int.MaxValue;
            for (int i = 0; i < samples.Length; i++) {
                float value = samples[i];
                if (value == MISSING) {
                    continue;
                }
                if (!(value >= -1000 && value <= 10000)) {
                    throw new InvalidDataException("Invalid elevation.");
                }
                lowest = Math.Min(lowest, value);
                highest = Math.Max(highest, value);
                int x = i % WIDTH - SIZE;
                int z = i / WIDTH - SIZE;
                int distance = x * x + z * z;
                if (distance < best) {
                    best = distance;
                    focusX = x;
                    focusZ = z;
                }
            }
            if (best == int.MaxValue) {
                throw new InvalidDataException("Empty ground patch.");
            }
        }

        public float focusHeight => samples[(focusZ + SIZE) * WIDTH + focusX + SIZE];

        public sealed class Tile {
            public readonly float bottom;
            public readonly float height;
            public readonly float[,] heights = new float[SIZE + 1, SIZE + 1];
            public bool[,] solid;

            public Tile(float bottom, float height) {
                this.bottom = bottom;
                this.height = height;
            }
        }

        public Tile Build(int column, int row) {
            int index = (row + 1) * 4 + column + 1;
            var range = ranges[index];
            if (range.step == 0) {
                return null;
            }
            var tile = new Tile(range.bottom, range.step * 32766);
            for (int z = 0; z <= SIZE; z++) {
                int offset = (row * SIZE + z) * WIDTH + column * SIZE;
                for (int x = 0; x <= SIZE; x++) {
                    float value = samples[offset + x];
                    if (value == MISSING) {
                        tile.solid ??= Coverage(column, row);
                        continue;
                    }
                    // Both owners round the same source value, including exact halfway cases.
                    int dx = x == 0 ? -1 : x == SIZE ? 1 : 0;
                    int dz = z == 0 ? -4 : z == SIZE ? 4 : 0;
                    float step = range.step;
                    if (dx != 0 || dz != 0) {
                        step = Math.Max(step, ranges[index + dx].step);
                        step = Math.Max(step, ranges[index + dz].step);
                        step = Math.Max(step, ranges[index + dx + dz].step);
                    }
                    float normalized = (MathF.Round(value / step) * step - range.bottom) / tile.height;
                    if (!(normalized >= 0 && normalized <= 1)) {
                        throw new InvalidDataException("Elevation outside declared range.");
                    }
                    tile.heights[z, x] = normalized;
                }
            }
            return tile;
        }

        bool[,] Coverage(int column, int row) {
            var solid = new bool[SIZE, SIZE];
            for (int z = 0; z < SIZE; z++) {
                for (int x = 0; x < SIZE; x++) {
                    int i = (row * SIZE + z) * WIDTH + column * SIZE + x;
                    solid[z, x] = samples[i] != MISSING && samples[i + 1] != MISSING
                        && samples[i + WIDTH] != MISSING && samples[i + WIDTH + 1] != MISSING;
                }
            }
            return solid;
        }
    }
}
