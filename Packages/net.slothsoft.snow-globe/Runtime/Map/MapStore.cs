using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Slothsoft.SnowGlobe.Map {
    // Metadata and photos are immutable for the life of this cache version.
    sealed class MapStore {
        const string ENDPOINT = "https://snow-globe.slothsoft.net/Terrain";

#pragma warning disable CS0649 // Filled by JsonUtility from the terrain API.
        [Serializable]
        sealed class Catalog {
            public int version;
            public int tileSize;
            public Block[] blocks;
        }

        [Serializable]
        sealed class Block {
            public string block;
            public string revision;
            public Tile[] tiles;
        }

        [Serializable]
        sealed class Tile {
            public string id;
        }
#pragma warning restore CS0649

        readonly string root;
        readonly Func<string, CancellationToken, Task<byte[]>> download;
        readonly Dictionary<string, Task<Block>> blocks = new();
        readonly CancellationToken token;

        public int downloads { get; private set; }

        public MapStore(string root, CancellationToken token, Func<string, CancellationToken, Task<byte[]>> download = null) {
            this.root = root;
            this.token = token;
            this.download = download ?? Download;
        }

        static (string key, string id) Address(Vector2Int tile) {
            int east = tile.x * MapViewport.TILE;
            int north = tile.y * MapViewport.TILE;
            return ($"{east / 2000 * 2}_{north / 2000 * 2}", $"{east}_{north}");
        }

        public async Task<byte[]> Photo(Vector2Int tile, CancellationToken visible) {
            var (key, id) = Address(tile);
            if (!blocks.TryGetValue(key, out var pending)) {
                pending = LoadBlock(key, id);
                blocks.Add(key, pending);
            }
            var block = await pending;
            visible.ThrowIfCancellationRequested();
            token.ThrowIfCancellationRequested();
            if (block == null || !Array.Exists(block.tiles, tile => tile.id == id)) {
                return null;
            }

            string path = PhotoPath(block, id);
            if (File.Exists(path)) {
                var saved = await File.ReadAllBytesAsync(path, visible);
                if (IsJpeg(saved)) {
                    return saved;
                }
            }

            visible.ThrowIfCancellationRequested();
            var bytes = await download($"{ENDPOINT}?tile={id}&layer=image&revision={block.revision}", visible);
            if (!IsJpeg(bytes)) {
                throw new InvalidDataException("Invalid aerial photograph.");
            }
            await Save(path, bytes, token);
            downloads++;
            return bytes;
        }

        public void Retry() {
            blocks.Clear();
        }

        string PhotoPath(Block block, string id) => Path.Combine(root, block.block, block.revision, id + ".jpg");

        public void DiscardPhoto(Vector2Int tile) {
            var (key, id) = Address(tile);
            if (blocks.TryGetValue(key, out var pending) && pending.IsCompletedSuccessfully && pending.Result != null) {
                File.Delete(PhotoPath(pending.Result, id));
            }
        }

        async Task<Block> LoadBlock(string key, string id) {
            string path = Path.Combine(root, key, "block.json");
            if (File.Exists(path)) {
                var saved = Parse(await File.ReadAllBytesAsync(path, token), key);
                if (saved != null) {
                    return saved;
                }
            }
            token.ThrowIfCancellationRequested();
            var bytes = await download($"{ENDPOINT}?tile={id}", token);
            if (bytes == null) {
                // A missing tile at the border need not mean its entire block is empty.
                var catalog = await download(ENDPOINT, token);
                var available = Parse(catalog, key);
                if (available == null) {
                    return null;
                }
                bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Catalog {
                    version = 1,
                    tileSize = MapViewport.TILE,
                    blocks = new[] { available }
                }));
            }
            var block = Parse(bytes, key) ?? throw new InvalidDataException("Invalid terrain catalogue.");
            await Save(path, bytes, token);
            return block;
        }

        static Block Parse(byte[] bytes, string key) {
            if (bytes == null || bytes.Length == 0) {
                return null;
            }
            try {
                var data = JsonUtility.FromJson<Catalog>(Encoding.UTF8.GetString(bytes));
                if (data == null || data.version != 1 || data.tileSize != MapViewport.TILE || data.blocks == null) {
                    return null;
                }
                var block = Array.Find(data.blocks, b => b != null && b.block == key);
                if (block?.tiles == null || block.revision?.Length != 16 || Array.Exists(block.tiles, t => string.IsNullOrEmpty(t?.id))) {
                    return null;
                }
                foreach (char c in block.revision) {
                    if (!Uri.IsHexDigit(c)) {
                        return null;
                    }
                }
                return block;
            } catch (ArgumentException) {
                return null;
            }
        }

        static bool IsJpeg(byte[] data) => data != null && data.Length > 4
            && data[0] == 255 && data[1] == 216 && data[^2] == 255 && data[^1] == 217;

        static async Task Save(string path, byte[] bytes, CancellationToken token) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
            try {
                await File.WriteAllBytesAsync(temp, bytes, token);
                token.ThrowIfCancellationRequested();
                File.Delete(path);
                File.Move(temp, path);
            } finally {
                File.Delete(temp);
            }
        }

        static async Task<byte[]> Download(string url, CancellationToken token) {
            var deadline = DateTime.UtcNow.AddMinutes(10);
            while (DateTime.UtcNow < deadline) {
                token.ThrowIfCancellationRequested();
                using var request = UnityWebRequest.Get(url);
                request.timeout = 30;
                request.redirectLimit = 0;
                using var cancellation = token.Register(request.Abort);
                try {
                    await request.SendWebRequest();
                } catch (Exception) when (request.responseCode == 404) {
                    return null;
                }
                token.ThrowIfCancellationRequested();
                if (request.responseCode == 404) {
                    return null;
                }
                if (request.responseCode == 200) {
                    return request.downloadHandler.data;
                }
                if (request.responseCode != 202) {
                    throw new IOException("Terrain unavailable.");
                }
                int delay = int.TryParse(request.GetResponseHeader("Retry-After"), out int seconds) ? seconds : 3;
                await Task.Delay(Math.Clamp(delay, 1, 60) * 1000, token);
            }
            throw new TimeoutException();
        }
    }
}
