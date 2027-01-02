using System.Threading;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Map {
    // The inactive scene template keeps Unity's terrain resources in the Android build.
    sealed class GroundView : MonoBehaviour {
        [SerializeField] private BallFollow follow;
        [SerializeField] private Terrain template;
        [SerializeField] private Camera mapCamera;
        [SerializeField] private Light sunlight;
        [SerializeField] private Material distantGround;
        public Material horizonMaterial => distantGround;
        public int terrainLayer => template.gameObject.layer;

        readonly Terrain[] terrains = new Terrain[4];
        readonly TerrainData[] data = new TerrainData[4];
        readonly TerrainLayer[] layers = new TerrainLayer[4];
        Texture2D aerial;
        Horizon horizon;
        Vector3 oldPosition;
        Quaternion oldRotation;
        Color oldBackground;
        float oldNear;
        float oldFar;
        float oldFov;
        int oldMask;
        public bool visible { get; private set; }
        public bool snow { get; private set; }

        public bool Show(GroundPatch patch, MapLocation.Fix target, MapStore store, string key, CancellationToken token) {
            var tr = mapCamera.transform;
            oldPosition = tr.position;
            oldRotation = tr.rotation;
            oldMask = mapCamera.cullingMask;
            oldBackground = mapCamera.backgroundColor;
            oldNear = mapCamera.nearClipPlane;
            oldFar = mapCamera.farClipPlane;
            oldFov = mapCamera.fieldOfView;
            visible = true;
            int origin = Mathf.FloorToInt(patch.lowest);
            for (int i = 0; i < terrains.Length; i++) {
                int x = i % 2;
                int z = i / 2;
                var tile = patch.Build(x, z);
                if (tile == null) {
                    continue;
                }

                const int size = GroundPatch.SIZE;
                var ground = data[i] = new TerrainData {
                    heightmapResolution = size + 1,
                    size = new Vector3(size, tile.height, size),
                    alphamapResolution = 16,
                    baseMapResolution = 32
                };
                ground.SetHeights(0, 0, tile.heights);
                if (tile.solid != null) {
                    ground.SetHoles(0, 0, tile.solid);
                }
                layers[i] = new TerrainLayer {
                    tileSize = new Vector2(size * 2, size * 2),
                    tileOffset = new Vector2(x * size, z * size),
                    diffuseTexture = Texture2D.whiteTexture,
                    smoothness = 0
                };
                ground.terrainLayers = new[] { layers[i] };

                var terrain = terrains[i] = Instantiate(template, transform);
                terrain.transform.position = new Vector3((x - 1) * size, tile.bottom - origin, (z - 1) * size);
                terrain.terrainData = ground;
                terrain.GetComponent<TerrainCollider>().terrainData = ground;
                terrain.gameObject.SetActive(true);
            }
            terrains[0]?.SetNeighbors(null, terrains[2], terrains[1], null);
            terrains[1]?.SetNeighbors(terrains[0], terrains[3], null, null);
            terrains[2]?.SetNeighbors(null, null, terrains[3], terrains[0]);
            terrains[3]?.SetNeighbors(terrains[2], null, null, terrains[1]);
            Physics.SyncTransforms();
            var above = new Vector3((float)(target.east - patch.west - GroundPatch.SIZE - 0.5),
                patch.highest - origin + 10, (float)(target.north - patch.south - GroundPatch.SIZE - 0.5));
            int mask = 1 << terrainLayer;
            if (!Physics.Raycast(above, Vector3.down, out var surface, above.y + 1, mask, QueryTriggerInteraction.Ignore)) {
                return false;
            }
            if (!follow.Drop(surface.point, mask)) {
                return false;
            }
            horizon = new Horizon(this, patch, store, key, token);
            snow = true;
            sunlight.enabled = true;
            mapCamera.cullingMask = mask | 1 << follow.ballLayer;
            mapCamera.backgroundColor = new Color(0.52f, 0.67f, 0.89f);
            return true;
        }

        void LateUpdate() => horizon?.Tick(mapCamera, follow.transform.position);

        // Match the exact quantized central surface, including its Y offset.
        public float BoundaryHeight(int x, int z, float fallback) {
            const int size = GroundPatch.SIZE;
            int i = (x >= 0 ? 1 : 0) + (z >= 0 ? 2 : 0);
            if (data[i] == null) {
                return fallback;
            }
            int localX = x < 0 ? x + size : x;
            int localZ = z < 0 ? z + size : z;
            return terrains[i].transform.position.y + data[i].GetHeight(localX, localZ);
        }

        public void SetPhoto(byte[] bytes) {
            aerial = new Texture2D(2, 2, TextureFormat.RGB24, true) {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            if (!aerial.LoadImage(bytes, true) || aerial.width != 1024 || aerial.height != 1024) {
                throw new System.IO.InvalidDataException("Invalid aerial texture.");
            }
            ToggleSurface();
        }

        public void ToggleSurface() {
            snow = !snow;
            horizon.SurfaceChanged();
            for (int i = 0; i < terrains.Length; i++) {
                if (layers[i] != null) {
                    layers[i].diffuseTexture = snow ? Texture2D.whiteTexture : aerial;
                    data[i].terrainLayers = new[] { layers[i] };
                    terrains[i].Flush();
                }
            }
        }

        public void Hide() {
            if (!visible) {
                return;
            }
            visible = false;
            if (follow != null) {
                follow.Stop();
            }
            horizon?.Dispose();
            horizon = null;
            // Scene unload can destroy the camera or light before the menu is disabled.
            if (mapCamera != null) {
                mapCamera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                mapCamera.cullingMask = oldMask;
                mapCamera.nearClipPlane = oldNear;
                mapCamera.farClipPlane = oldFar;
                mapCamera.fieldOfView = oldFov;
                mapCamera.backgroundColor = oldBackground;
            }
            if (sunlight != null) {
                sunlight.enabled = false;
            }
            for (int i = 0; i < terrains.Length; i++) {
                if (terrains[i] != null) {
                    terrains[i].gameObject.SetActive(false);
                    Destroy(terrains[i].gameObject);
                    terrains[i] = null;
                }
                Destroy(data[i]);
                Destroy(layers[i]);
                data[i] = null;
                layers[i] = null;
            }
            Destroy(aerial);
            aerial = null;
        }
    }
}
