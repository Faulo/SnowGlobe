using System.Threading;
using Slothsoft.SnowGlobe.Player;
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
        GroundPatch patch;
        RenderTexture portrait;
        Horizon horizon;
        Vector3 oldPosition;
        Quaternion oldRotation;
        Color oldBackground;
        float oldNear;
        float oldFar;
        float oldFov;
        int oldMask;
        bool visible;
        public bool hasTarget => follow != null && patch != null;
        public bool snow { get; private set; }
        public bool hasPhoto => aerial != null;
        public float speed => follow.speed;
        public BallController controller => follow != null ? follow.controller : null;
        public float elevation => Mathf.Floor(patch.lowest) + follow.transform.position.y;
        public MapLocation.Fix ballPoint => patch.MapPoint(follow.transform.position.x, follow.transform.position.z);

        public RenderTexture OpenMap() {
            portrait = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32);
            follow.Spawn();
            CaptureBall();
            return portrait;
        }

        void CaptureBall() {
            sunlight.enabled = true;
            follow.Capture(portrait);
            sunlight.enabled = visible;
        }

        public void CloseMap() {
            if (follow != null) {
                follow.Stop();
            }
            Destroy(portrait);
            portrait = null;
        }

        public bool Show(GroundPatch patch, MapLocation.Fix target, MapStore store, string key, CancellationToken token) {
            this.patch = patch;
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
            var above = new Vector3((float)(target.east - patch.centreEast),
                patch.highest - origin + 10, (float)(target.north - patch.centreNorth));
            int mask = 1 << terrainLayer;
            if (!Physics.Raycast(above, Vector3.down, out var surface, above.y + 1, mask, QueryTriggerInteraction.Ignore)) {
                return false;
            }
            if (!follow.Prepare(surface.point, mask)) {
                return false;
            }
            horizon = new Horizon(this, patch, store, key, token);
            snow = true;
            EnableCamera();
            return true;
        }

        void EnableCamera() {
            sunlight.enabled = true;
            mapCamera.cullingMask = 1 << terrainLayer | 1 << follow.ballLayer;
            mapCamera.backgroundColor = new Color(0.52f, 0.67f, 0.89f);
        }

        public void Suspend() {
            follow.Suspend();
            CaptureBall();
        }

        public void Park() {
            follow.StopCamera();
            mapCamera.cullingMask = 0;
            sunlight.enabled = false;
        }

        public void ReturnToBall() {
            follow.StartCamera();
            EnableCamera();
        }

        public void Resume() => follow.Resume();

        public void Stream() => horizon.Tick(mapCamera, follow.transform.position);

        public float MapYaw() {
            var point = ballPoint;
            var north = MapLocation.Native(point.east, point.north + 100, patch.epsg);
            var position = follow.transform.position;
            return Mathf.Atan2((float)(north.east - patch.centreEast) - position.x,
                (float)(north.north - patch.centreNorth) - position.z) * Mathf.Rad2Deg;
        }

        public MapFlight Fly(float progress, float height, float yaw) {
            var cam = mapCamera.transform;
            var frame = new MapFlight(progress, height, yaw, mapCamera.fieldOfView, follow.transform.position,
                new Pose(cam.position, cam.rotation));
            var position = frame.pose.position;
            var pivot = follow.transform.position;
            var offset = position - pivot;
            // Cinemachine protects the final shot. Also check the arc across the hillside.
            if (progress < 1 && Physics.SphereCast(pivot, 0.2f, offset.normalized, out var hit,
                offset.magnitude, 1 << terrainLayer, QueryTriggerInteraction.Ignore)) {
                position = pivot + offset.normalized * hit.distance;
            }
            cam.SetPositionAndRotation(position, frame.pose.rotation);
            return frame;
        }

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
                follow.StopCamera();
            }
            patch = null;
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
