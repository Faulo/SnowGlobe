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
        readonly MapStats stats;

        public int downloads { get; private set; }

        public MapStore(string root, CancellationToken token, Func<string, CancellationToken, Task<byte[]>> download = null, MapStats stats = null) {
            this.root = root;
            this.token = token;
            this.stats = stats;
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

        public static string GroundKey(MapViewport view) {
            double east = Math.Round(view.east / 128) * 128;
            double north = Math.Round(view.north / 128) * 128;
            return FormattableString.Invariant($"{east}_{north}");
        }

        public async Task<GroundPatch> Ground(string key, CancellationToken visible) {
            visible.ThrowIfCancellationRequested();
            string path = Path.Combine(root, "SGH1", key + ".bin");
            if (File.Exists(path)) {
                try {
                    return new GroundPatch(await File.ReadAllBytesAsync(path, visible));
                } catch (InvalidDataException) {
                    File.Delete(path);
                }
            }
            byte[] bytes = await download($"{ENDPOINT}?tile={key}&layer=ground", visible);
            if (bytes == null) {
                return null;
            }
            var patch = new GroundPatch(bytes);
            await Save(path, bytes, visible);
            return patch;
        }

        public async Task<byte[]> GroundImage(string key, CancellationToken visible) {
            visible.ThrowIfCancellationRequested();
            string path = Path.Combine(root, "SGH1", key + ".jpg");
            if (File.Exists(path)) {
                var saved = await File.ReadAllBytesAsync(path, visible);
                if (IsJpeg(saved)) {
                    return saved;
                }
            }
            byte[] bytes = await download($"{ENDPOINT}?tile={key}&layer=ground-image", visible);
            if (bytes == null || !IsJpeg(bytes)) {
                throw new InvalidDataException("Invalid ground image.");
            }
            await Save(path, bytes, visible);
            return bytes;
        }

        public void DiscardGroundImage(string key) => File.Delete(Path.Combine(root, "SGH1", key + ".jpg"));

        public async Task<byte[]> Horizon(string key, HorizonTile tile, bool image, CancellationToken visible) {
            visible.ThrowIfCancellationRequested();
            string path = HorizonPath(tile, image);
            if (File.Exists(path)) {
                var saved = await File.ReadAllBytesAsync(path, visible);
                if (image ? IsJpeg(saved) : tile.Valid(saved)) {
                    return saved;
                }
                File.Delete(path);
            }
            string layer = image ? "horizon-image" : "horizon";
            var bytes = await download($"{ENDPOINT}?tile={key}&layer={layer}&{tile.query}", visible);
            if (bytes == null) {
                return null;
            }
            if (!(image ? IsJpeg(bytes) : tile.Valid(bytes))) {
                throw new InvalidDataException("Invalid horizon response.");
            }
            await Save(path, bytes, visible);
            return bytes;
        }

        public string HorizonPath(HorizonTile tile, bool image) =>
            Path.Combine(root, "SGL1", tile.id + (image ? ".jpg" : ".bin"));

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

        async Task<byte[]> Download(string url, CancellationToken token) {
            var deadline = DateTime.UtcNow.AddMinutes(10);
            bool retryServerError = true;
            while (DateTime.UtcNow < deadline) {
                var (data, retry, serverError) = await Request(url, token);
                if (retry == 0) {
                    return data;
                }
                if (serverError) {
                    if (!retryServerError) {
                        throw new IOException("Terrain temporarily unavailable.");
                    }
                    retryServerError = false;
                }
                await Task.Delay(TimeSpan.FromSeconds(retry), token);
            }
            throw new TimeoutException("Terrain preparation timed out.");
        }

        async Task<(byte[] data, int retry, bool serverError)> Request(string url, CancellationToken token) {
            token.ThrowIfCancellationRequested();
            using var request = UnityWebRequest.Get(url);
            request.timeout = 30;
            request.redirectLimit = 0;
            using var cancellation = token.Register(request.Abort);
            stats?.Begin(request);
            try {
                await request.SendWebRequest();
            } catch (Exception) when (request.responseCode >= 400) {
                // Unity versions differ in whether HTTP errors throw on await.
            } finally {
                stats?.End(request);
            }
            token.ThrowIfCancellationRequested();
            if (request.responseCode is 202 or 502 or 503 or 504) {
                int seconds = int.TryParse(request.GetResponseHeader("Retry-After"), out int delay) ? delay : 3;
                return (null, Math.Clamp(seconds, 1, 60), request.responseCode != 202);
            }
            if (request.responseCode == 404) {
                return (null, 0, false);
            }
            if (request.responseCode != 200 || request.result != UnityWebRequest.Result.Success) {
                throw new IOException($"Terrain unavailable (HTTP {request.responseCode}).");
            }
            return (request.downloadHandler.data, 0, false);
        }
    }
}
