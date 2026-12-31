using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Slothsoft.SnowGlobe.Editor {
    // Diagnostic view of two adjacent tiles. No assets are written to the project.
    sealed class TerrainSample : IDisposable {
        const int SIZE = 250;
        const int PIXELS = 512;
        const int WIDTH = SIZE * 2;

#pragma warning disable CS0649 // Populated by JsonUtility from the Farah response.
        [Serializable]
        sealed class Catalog {
            public int version;
            public int tileSize;
            public Block[] blocks;
        }

        [Serializable]
        sealed class Block {
            public string revision;
            public Tile[] tiles;
        }

        [Serializable]
        sealed class Tile {
            public string id;
            public int buildingCount;
        }

        [Serializable]
        sealed class Buildings {
            public Building[] buildings;
        }

        [Serializable]
        sealed class Building {
            public Surface[] surfaces;
        }

        [Serializable]
        sealed class Surface {
            public bool roof;
            public Ring[] rings;
        }

        [Serializable]
        sealed class Ring {
            public float[] xyz;
        }
#pragma warning restore CS0649

        public readonly Mesh ground = new() { indexFormat = IndexFormat.UInt32 };
        public readonly Mesh outlines = new() { indexFormat = IndexFormat.UInt32 };
        public readonly Texture2D photo = new(PIXELS * 2, PIXELS, TextureFormat.RGB24, true) {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        public int buildingCount { get; private set; }

        static readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(30) };

        public static async Task<TerrainSample> Load(string endpoint, int east, int north, CancellationToken token, Action<string> progress = null) {
            async Task<byte[]> Fetch(string url) {
                using var response = await client.GetAsync(url, token);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync();
            }

            async Task<Block> RequestBlock(string id) {
                var deadline = DateTime.UtcNow.AddMinutes(10);
                while (DateTime.UtcNow < deadline) {
                    using var response = await client.GetAsync($"{endpoint}?tile={id}", token);
                    if (response.StatusCode == HttpStatusCode.Accepted) {
                        progress?.Invoke($"Preparing terrain for {id}…");
                        var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(3);
                        await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(delay.TotalSeconds, 1, 60)), token);
                        continue;
                    }
                    if (response.StatusCode == HttpStatusCode.NotFound) {
                        throw new InvalidDataException($"No terrain coverage for {id}.");
                    }
                    response.EnsureSuccessStatusCode();
                    var catalog = Parse<Catalog>(await response.Content.ReadAsByteArrayAsync());
                    if (catalog.version != 1 || catalog.tileSize != SIZE) {
                        throw new InvalidDataException("Unsupported terrain format.");
                    }
                    return Array.Find(catalog.blocks, b => Array.Exists(b.tiles, t => t.id == id))
                        ?? throw new InvalidDataException($"No tile {id} in this catalogue.");
                }
                throw new TimeoutException($"Still waiting for {id}. Try loading again later.");
            }

            var block = await RequestBlock($"{east}_{north}");
            token.ThrowIfCancellationRequested();
            var sample = new TerrainSample();
            try {
                var heights = new short[WIDTH * SIZE];
                var vertices = new List<Vector3>();
                var lines = new[] { new List<int>(), new List<int>() };
                for (int i = 0; i < 2; i++) {
                    string id = $"{east + i * SIZE}_{north}";
                    if (!Array.Exists(block.tiles, t => t.id == id)) {
                        block = await RequestBlock(id);
                    }
                    progress?.Invoke($"Downloading {id}…");
                    string url = $"{endpoint}?tile={id}&revision={block.revision}&layer=";
                    var elevation = Fetch(url + "height");
                    var image = Fetch(url + "image");
                    var geometry = Fetch(url + "buildings");
                    await Task.WhenAll(elevation, image, geometry);
                    token.ThrowIfCancellationRequested();
                    ReadHeights(await elevation, i, heights);
                    sample.ReadPhoto(await image, i);
                    var buildings = Parse<Buildings>(await geometry).buildings;
                    if (buildings.Length != Array.Find(block.tiles, t => t.id == id).buildingCount) {
                        throw new InvalidDataException("Building count changed during download.");
                    }
                    AddOutlines(buildings, i, vertices, lines);
                    sample.buildingCount += buildings.Length;
                }
                sample.photo.Apply(true, true);
                sample.outlines.SetVertices(vertices);
                sample.outlines.subMeshCount = 2;
                for (int i = 0; i < lines.Length; i++) {
                    sample.outlines.SetIndices(lines[i], MeshTopology.Lines, i);
                }
                sample.BuildGround(heights);
                return sample;
            } catch {
                sample.Dispose();
                throw;
            }
        }

        static T Parse<T>(byte[] data) => JsonUtility.FromJson<T>(System.Text.Encoding.UTF8.GetString(data));

        internal static void ReadHeights(byte[] bytes, int tile, short[] heights) {
            if (bytes.Length != SIZE * SIZE * 2) {
                throw new InvalidDataException("Invalid height field length.");
            }
            for (int i = 0; i < bytes.Length; i += 2) {
                int cell = i / 2;
                heights[cell / SIZE * WIDTH + tile * SIZE + cell % SIZE] = (short)(bytes[i] | bytes[i + 1] << 8);
            }
        }

        void ReadPhoto(byte[] bytes, int tile) {
            var image = new Texture2D(2, 2);
            try {
                if (!image.LoadImage(bytes) || image.width != PIXELS || image.height != PIXELS) {
                    throw new InvalidDataException("Expected 512 × 512 imagery.");
                }
                photo.SetPixels(tile * PIXELS, 0, PIXELS, PIXELS, image.GetPixels());
            } finally {
                Object.DestroyImmediate(image);
            }
        }

        static void AddOutlines(Building[] buildings, int tile, List<Vector3> vertices, List<int>[] lines) {
            foreach (var building in buildings) {
                foreach (var surface in building.surfaces) {
                    var indices = lines[surface.roof ? 1 : 0];
                    foreach (var ring in surface.rings) {
                        var xyz = ring.xyz;
                        int start = vertices.Count;
                        for (int i = 0; i < xyz.Length; i += 3) {
                            indices.Add(vertices.Count);
                            vertices.Add(new Vector3(xyz[i] + tile * SIZE, xyz[i + 1], xyz[i + 2]));
                            indices.Add(i + 3 == xyz.Length ? start : vertices.Count);
                        }
                    }
                }
            }
        }

        internal void BuildGround(short[] heights) {
            var vertices = new Vector3[heights.Length];
            var uv = new Vector2[heights.Length];
            var indices = new List<int>(heights.Length * 6);
            // Join cell centres across the tile boundary just like any pair of columns.
            for (int i = 0; i < heights.Length; i++) {
                if (heights[i] == short.MinValue) {
                    continue;
                }
                float x = i % WIDTH + 0.5f;
                float z = SIZE - i / WIDTH - 0.5f;
                vertices[i] = new Vector3(x, heights[i] * 0.1f, z);
                uv[i] = new Vector2(x / WIDTH, z / SIZE);
                int next = i + WIDTH;
                if (i % WIDTH == WIDTH - 1 || next >= heights.Length || heights[i + 1] == short.MinValue
                    || heights[next] == short.MinValue || heights[next + 1] == short.MinValue) {
                    continue;
                }
                indices.Add(i);
                indices.Add(i + 1);
                indices.Add(next);
                indices.Add(next);
                indices.Add(i + 1);
                indices.Add(next + 1);
            }
            if (indices.Count == 0) {
                throw new InvalidDataException("No valid ground in this sample.");
            }
            ground.vertices = vertices;
            ground.uv = uv;
            ground.SetTriangles(indices, 0);
            var extent = new Bounds(vertices[indices[0]], Vector3.zero);
            foreach (int i in indices) {
                extent.Encapsulate(vertices[i]);
            }
            ground.bounds = extent;
        }

        public void Dispose() {
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(outlines);
            Object.DestroyImmediate(photo);
        }
    }
}
