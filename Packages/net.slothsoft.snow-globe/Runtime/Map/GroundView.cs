using UnityEngine;

namespace Slothsoft.SnowGlobe.Map {
    // The inactive scene template keeps Unity's terrain resources in the Android build.
    sealed class GroundView : MonoBehaviour {
        [SerializeField] private Terrain template;
        [SerializeField] private Camera mapCamera;
        [SerializeField] private Light sunlight;

        readonly Terrain[] terrains = new Terrain[4];
        readonly TerrainData[] data = new TerrainData[4];
        readonly TerrainLayer[] layers = new TerrainLayer[4];
        Texture2D aerial;
        Vector3 focus;
        float pitch;
        float yaw;
        float distance;
        Vector3 oldPosition;
        Quaternion oldRotation;
        Color oldBackground;
        int oldMask;
        public bool visible { get; private set; }
        public bool snow { get; private set; }

        public void Show(GroundPatch patch) {
            var tr = mapCamera.transform;
            oldPosition = tr.position;
            oldRotation = tr.rotation;
            oldMask = mapCamera.cullingMask;
            oldBackground = mapCamera.backgroundColor;
            visible = true;
            int origin = Mathf.FloorToInt(patch.lowest);
            focus = new Vector3(patch.focusX, patch.focusHeight - origin, patch.focusZ);
            pitch = 48;
            yaw = 0;
            distance = 420;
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
            snow = true;
            sunlight.enabled = true;
            mapCamera.cullingMask = 1 << template.gameObject.layer;
            mapCamera.backgroundColor = new Color(0.52f, 0.67f, 0.89f);
            Orbit(Vector2.zero, 1);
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
            for (int i = 0; i < terrains.Length; i++) {
                if (layers[i] != null) {
                    layers[i].diffuseTexture = snow ? Texture2D.whiteTexture : aerial;
                    data[i].terrainLayers = new[] { layers[i] };
                    terrains[i].Flush();
                }
            }
        }

        public void Orbit(Vector2 delta, float zoom) {
            pitch = Mathf.Clamp(pitch + delta.y * 0.25f, 18, 88);
            yaw = Mathf.Repeat(yaw - delta.x * 0.4f, 360);
            distance = Mathf.Clamp(distance / zoom, 12, 700);
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var position = focus - rotation * Vector3.forward * distance;
            // Keep the eye above the slope when rotating towards higher ground.
            foreach (var terrain in terrains) {
                if (terrain == null) {
                    continue;
                }
                Vector3 local = position - terrain.transform.position;
                if (local.x >= 0 && local.z >= 0 && local.x <= GroundPatch.SIZE && local.z <= GroundPatch.SIZE) {
                    position.y = Mathf.Max(position.y, terrain.SampleHeight(position) + terrain.transform.position.y + 3);
                }
            }
            mapCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        }

        public void Hide() {
            if (!visible) {
                return;
            }
            visible = false;
            // Scene unload can destroy the camera or light before the menu is disabled.
            if (mapCamera != null) {
                mapCamera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                mapCamera.cullingMask = oldMask;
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
