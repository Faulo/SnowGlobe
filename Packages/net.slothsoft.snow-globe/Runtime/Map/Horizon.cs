using System;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Slothsoft.SnowGlobe.Map {
    // At most sixteen resident tiles around the starting patch, retained for the run.
    sealed class Horizon : IDisposable {
        sealed class Cell {
            public HorizonTile tile;
            public Bounds bounds;
            public GameObject owner;
            public MeshRenderer renderer;
            public Mesh mesh;
            public Texture2D photo;
            public CancellationTokenSource request;
            public bool missing;
            public bool visible;
            public bool nearby;
            public bool collision;
            public float retry;
        }

        readonly Cell[] cells = new Cell[16];
        readonly Plane[] planes = new Plane[6];
        readonly MaterialPropertyBlock properties = new();
        static readonly int baseMap = Shader.PropertyToID("_BaseMap");
        readonly GroundView view;
        readonly MapStore store;
        readonly string key;
        readonly float origin;
        readonly CancellationToken token;
        int loaders;
        int images;
        float refreshAt;

        public Horizon(GroundView view, GroundPatch patch, MapStore store, string key, CancellationToken token) {
            this.view = view;
            this.store = store;
            this.key = key;
            this.token = token;
            origin = Mathf.Floor(patch.lowest);
            int i = 0;
            for (int size = 512; size <= 1536; size *= 3) {
                for (int z = -1; z <= 1; z++) {
                    for (int x = -1; x <= 1; x++) {
                        if (x != 0 || z != 0) {
                            var tile = new HorizonTile(patch, size, x, z);
                            cells[i++] = new Cell {
                                tile = tile,
                                bounds = tile.Bounds((patch.lowest + patch.highest) / 2 - origin, patch.highest - patch.lowest)
                            };
                        }
                    }
                }
            }
        }

        public void Tick(Camera camera, Vector3 position) {
            if (token.IsCancellationRequested || Time.unscaledTime < refreshAt) {
                return;
            }
            // The follow camera is always moving. Refresh on a timer instead of waiting for stillness.
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            foreach (var cell in cells) {
                cell.nearby = cell.bounds.SqrDistance(position) < 150 * 150;
                cell.visible = cell.nearby || GeometryUtility.TestPlanesAABB(planes, cell.bounds);
                if (!cell.visible) {
                    cell.request?.Cancel();
                } else if (cell.nearby && cell.mesh != null && !cell.collision) {
                    EnableCollision(cell);
                }
            }
            while (loaders < 2 || images < 2) {
                Cell next = null;
                float best = float.PositiveInfinity;
                foreach (var cell in cells) {
                    if (!cell.visible || cell.missing || cell.photo != null || cell.request != null) {
                        continue;
                    }
                    bool image = cell.mesh != null;
                    if (image ? images >= 2 || view.snow : loaders >= 2) {
                        continue;
                    }
                    if (cell.retry > Time.unscaledTime) {
                        continue;
                    }
                    float distance = cell.bounds.SqrDistance(position);
                    if (distance < best) {
                        best = distance;
                        next = cell;
                    }
                }
                if (next == null) {
                    break;
                }
                Load(next, next.mesh != null);
            }
            refreshAt = Time.unscaledTime + 0.25f;
        }

        async void Load(Cell cell, bool image) {
            if (image) {
                images++;
            } else {
                loaders++;
            }
            using var request = CancellationTokenSource.CreateLinkedTokenSource(token);
            cell.request = request;
            try {
                var bytes = await store.Horizon(key, cell.tile, image, request.Token);
                request.Token.ThrowIfCancellationRequested();
                if (bytes == null) {
                    cell.missing = true;
                    return;
                }
                if (image) {
                    var texture = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
                    if (!texture.LoadImage(bytes, true) || texture.width != 512 || texture.height != 512) {
                        Object.Destroy(texture);
                        File.Delete(store.HorizonPath(cell.tile, true));
                        throw new InvalidDataException("Invalid horizon photo.");
                    }
                    cell.photo = texture;
                    Apply(cell);
                } else {
                    cell.mesh = cell.tile.Build(bytes, origin, view.BoundaryHeight);
                    if (cell.mesh == null) {
                        cell.missing = true;
                        return;
                    }
                    cell.owner = new GameObject(cell.tile.id) { layer = view.terrainLayer };
                    cell.owner.transform.SetParent(view.transform, false);
                    cell.owner.transform.position = cell.tile.corner;
                    cell.owner.AddComponent<MeshFilter>().sharedMesh = cell.mesh;
                    cell.renderer = cell.owner.AddComponent<MeshRenderer>();
                    cell.renderer.sharedMaterial = view.horizonMaterial;
                    cell.renderer.shadowCastingMode = ShadowCastingMode.Off;
                    cell.bounds = cell.renderer.bounds;
                    if (cell.nearby) {
                        EnableCollision(cell);
                    }
                }
            } catch (Exception) when (request.IsCancellationRequested) {
                // A new frustum or leaving the viewer cancelled this request.
            } catch (Exception e) {
                Debug.LogWarning(e.Message);
                cell.retry = Time.unscaledTime + 30;
            } finally {
                cell.request = null;
                if (image) {
                    images--;
                } else {
                    loaders--;
                }
            }
        }

        static void EnableCollision(Cell cell) {
            cell.owner.AddComponent<MeshCollider>().sharedMesh = cell.mesh;
            cell.collision = true;
        }

        void Apply(Cell cell) {
            properties.SetTexture(baseMap, view.snow ? Texture2D.whiteTexture : cell.photo);
            cell.renderer.SetPropertyBlock(properties);
        }

        public void SurfaceChanged() {
            foreach (var cell in cells) {
                if (cell.photo != null) {
                    Apply(cell);
                }
            }
        }

        public void Dispose() {
            foreach (var cell in cells) {
                cell.request?.Cancel();
                if (cell.owner != null) {
                    cell.owner.SetActive(false);
                    Object.Destroy(cell.owner);
                }
                Object.Destroy(cell.photo);
                Object.Destroy(cell.mesh);
            }
        }
    }
}
