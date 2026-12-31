using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Slothsoft.SnowGlobe.Map {
    sealed class MapStore {
        const string ENDPOINT = "https://snow-globe.slothsoft.net/Terrain";
        readonly string root;
        readonly Func<string, CancellationToken, Task<byte[]>> download;
        readonly CancellationToken token;

        public int downloads { get; private set; }

        public MapStore(string root, CancellationToken token, Func<string, CancellationToken, Task<byte[]>> download = null) {
            this.root = root;
            this.token = token;
            this.download = download ?? Download;
        }

        string PhotoPath(Vector2Int tile, int size) {
            int east = tile.x * size;
            int north = tile.y * size;
            string name = $"{east}_{north}.jpg";
            string path = Path.Combine(root, "photos", size.ToString(), east.ToString(), name);
            // Build 9 stored 250 m photos under a block and revision. Reuse those offline.
            if (size == MapViewport.TILE && !File.Exists(path)) {
                string block = Path.Combine(root, $"{east / 2000 * 2}_{north / 2000 * 2}");
                if (Directory.Exists(block)) {
                    foreach (string revision in Directory.EnumerateDirectories(block)) {
                        string legacy = Path.Combine(revision, name);
                        if (File.Exists(legacy)) {
                            return legacy;
                        }
                    }
                }
            }
            return path;
        }

        public async Task<byte[]> Photo(Vector2Int tile, int size, CancellationToken visible) {
            visible.ThrowIfCancellationRequested();
            token.ThrowIfCancellationRequested();
            string path = PhotoPath(tile, size);
            if (File.Exists(path)) {
                var saved = await File.ReadAllBytesAsync(path, visible);
                if (IsJpeg(saved)) {
                    return saved;
                }
            }
            string id = $"{tile.x * size}_{tile.y * size}";
            var bytes = await download($"{ENDPOINT}?tile={id}&layer=photo&size={size}", visible);
            if (bytes == null) {
                return null;
            }
            if (!IsJpeg(bytes)) {
                throw new InvalidDataException("Invalid aerial photograph.");
            }
            await Save(path, bytes, token);
            downloads++;
            return bytes;
        }

        public void DiscardPhoto(Vector2Int tile, int size) => File.Delete(PhotoPath(tile, size));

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
            if (request.responseCode != 200) {
                throw new IOException("Terrain unavailable.");
            }
            return request.downloadHandler.data;
        }
    }
}
