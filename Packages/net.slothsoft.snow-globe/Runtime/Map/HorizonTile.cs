using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Map {
    // Each ring surrounds a 3x3 group from the previous level. All distances are native metres.
    readonly struct HorizonTile {
        const int CELLS = 128;
        const int WIDTH = CELLS + 1;
        const int HEADER = 20;
        const float MISSING = -9999;
        public readonly int size;
        public readonly int x;
        public readonly int z;
        readonly int epsg;
        readonly int west;
        readonly int south;
        public readonly Vector3 corner;

        public HorizonTile(GroundPatch patch, int size, int x, int z) {
            this.size = size;
            this.x = x;
            this.z = z;
            epsg = patch.epsg;
            int left = x * size - size / 2;
            int bottom = z * size - size / 2;
            west = patch.west + GroundPatch.SIZE + left;
            south = patch.south + GroundPatch.SIZE + bottom;
            corner = new Vector3(left, 0, bottom);
        }

        public string id => FormattableString.Invariant($"{epsg}_{west}_{south}_{size}");
        public string query => FormattableString.Invariant($"size={size}&offset={x}_{z}");

        public Bounds Bounds(float y, float relief) {
            var centre = new Vector3(x * size, y, z * size);
            // Conservative height interval before the client knows this tile's actual range.
            return new Bounds(centre, new Vector3(size, size * 0.8f + relief, size));
        }

        int subdivisions => size == 512 ? 4 : 3;
        int edgeWidth => CELLS * subdivisions + 1;
        int count => WIDTH * WIDTH + 4 * edgeWidth;

        public bool Valid(byte[] bytes) => bytes.Length == HEADER + 4 * count
            && BitConverter.ToInt32(bytes, 0) == 0x314C4753
            && BitConverter.ToInt32(bytes, 4) == epsg && BitConverter.ToInt32(bytes, 8) == west
            && BitConverter.ToInt32(bytes, 12) == south && BitConverter.ToInt32(bytes, 16) == size;

        public Mesh Build(byte[] bytes, float origin, Func<int, int, float, float> boundaryHeight) {
            if (!Valid(bytes)) {
                throw new InvalidDataException("Mismatched horizon tile.");
            }
            var samples = new float[count];
            Buffer.BlockCopy(bytes, HEADER, samples, 0, count * 4);
            var vertices = new List<Vector3>(WIDTH * WIDTH + edgeWidth);
            var uv = new List<Vector2>(vertices.Capacity);
            var indices = new List<int>(6 * CELLS * CELLS + 3 * edgeWidth);
            int step = size / CELLS;
            int span = size;
            int Add(int east, int north, float y) {
                if (y != MISSING && !(y >= -1000 && y <= 10000)) {
                    throw new InvalidDataException("Invalid horizon height.");
                }
                vertices.Add(new Vector3(east, y == MISSING ? MISSING : y - origin, north));
                uv.Add(new Vector2((float)east / span, (float)north / span));
                return vertices.Count - 1;
            }
            void Triangle(int a, int b, int c) {
                if (vertices[a].y == MISSING || vertices[b].y == MISSING || vertices[c].y == MISSING) {
                    return;
                }
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            for (int j = 0; j < WIDTH; j++) {
                for (int i = 0; i < WIDTH; i++) {
                    Add(i * step, j * step, samples[j * WIDTH + i]);
                }
            }

            // Only a cardinal neighbour touches a finer side. Split the boundary triangle
            // into a fan whose outer vertices coincide with every sample on that side.
            bool vertical = z == 0;
            int side = x > 0 ? 0 : x < 0 ? 1 : z > 0 ? 2 : 3;
            int split = subdivisions;
            int[] edge = null;
            if (x == 0 || z == 0) {
                edge = new int[edgeWidth];
                int fixedAxis = side % 2 == 0 ? 0 : size;
                for (int i = 0; i < edge.Length; i++) {
                    int axis = i * (step / split);
                    int east = vertical ? fixedAxis : axis;
                    int north = vertical ? axis : fixedAxis;
                    float h = samples[WIDTH * WIDTH + edgeWidth * side + i];
                    int index = i % split == 0 ? north / step * WIDTH + east / step : Add(east, north, h);
                    if (size == 512 && h != MISSING) {
                        float y = boundaryHeight((int)corner.x + east, (int)corner.z + north, h - origin);
                        vertices[index] = new Vector3(east, y, north);
                    }
                    edge[i] = index;
                }
            }
            void Fan(int cell, int opposite, bool reverse) {
                for (int k = cell * split; k < (cell + 1) * split; k++) {
                    Triangle(edge[reverse ? k + 1 : k], edge[reverse ? k : k + 1], opposite);
                }
            }
            for (int j = 0; j < CELLS; j++) {
                for (int i = 0; i < CELLS; i++) {
                    int sw = j * WIDTH + i, nw = sw + WIDTH, se = sw + 1, ne = nw + 1;
                    if (edge != null && side == 0 && i == 0) {
                        Fan(j, ne, false);
                    } else if (edge != null && side == 3 && j == CELLS - 1) {
                        Fan(i, sw, false);
                    } else {
                        Triangle(sw, nw, ne);
                    }
                    if (edge != null && side == 1 && i == CELLS - 1) {
                        Fan(j, sw, true);
                    } else if (edge != null && side == 2 && j == 0) {
                        Fan(i, ne, true);
                    } else {
                        Triangle(sw, ne, se);
                    }
                }
            }
            if (indices.Count == 0) {
                return null;
            }
            // Unreferenced no-data vertices must not inflate the renderer bounds.
            for (int i = 0; i < vertices.Count; i++) {
                if (vertices[i].y == MISSING) {
                    vertices[i] = Vector3.zero;
                }
            }
            var mesh = new Mesh { name = id };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
