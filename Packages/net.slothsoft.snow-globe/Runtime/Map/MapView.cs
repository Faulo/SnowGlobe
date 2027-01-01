using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Slothsoft.SnowGlobe.Map {
    sealed class MapView : IDisposable {
        const string VIEW = "SnowGlobe.Map.v1";
        const int LOAD_LIMIT = 4;
        readonly VisualElement menu;
        readonly VisualElement screen;
        readonly VisualElement viewport;
        readonly Button zoomIn;
        readonly Button zoomOut;
        readonly Button retry;
        readonly Button locate;
        readonly Button terrain;
        readonly Button surface;
        readonly GroundView ground;
        readonly Label groundStatus;
        readonly Label credit;
        CancellationTokenSource terrainLoad;
        readonly VisualElement marker;
        readonly Label locationMessage;
        readonly IVisualElementScheduledItem hideMessage;
        CancellationTokenSource lookup;
        MapLocation.Fix? location;
        readonly Label status;
        readonly Label scale;
        readonly MapViewport view;
        readonly MapStore store;
        readonly CancellationTokenSource lifetime = new();
        readonly Dictionary<Vector2Int, Cell> cells = new();
        readonly Dictionary<(Vector2Int key, int grid), Cell> previous = new();
        readonly List<(Vector2Int key, int grid)> expired = new();
        readonly MapViewport display = new();
        RectInt? loadedArea;
        readonly List<Vector2Int> removed = new();
        readonly IVisualElementScheduledItem settle;
        int first = -1;
        int second = -1;
        Vector2 a;
        Vector2 b;
        bool moving;
        bool dirty;
        int scaleMetres;
        int grid;

        enum State { Waiting, Loading, Ready, Empty, Failed }

        sealed class Cell : IDisposable {
            public readonly Image image = new() { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
            public readonly CancellationTokenSource visible = new();
            public State state;

            public void Dispose() {
                visible.Cancel();
                visible.Dispose();
                image.RemoveFromHierarchy();
                if (image.image != null) {
                    Object.Destroy(image.image);
                }
            }
        }

        public MapView(VisualElement root, GroundView ground) {
            this.ground = ground;
            menu = root.Q("landscape");
            screen = root.Q("map");
            viewport = screen.Q("viewport");
            zoomIn = screen.Q<Button>("zoom-in");
            zoomOut = screen.Q<Button>("zoom-out");
            retry = screen.Q<Button>("retry");
            locate = screen.Q<Button>("locate");
            terrain = screen.Q<Button>("terrain");
            surface = screen.Q<Button>("surface");
            groundStatus = screen.Q<Label>("ground-status");
            credit = screen.Q<Label>("credit");
            terrain.Localize("ground.open");
            terrain.clicked += ToggleGround;
            surface.clicked += ToggleSurface;
            marker = screen.Q("location-marker");
            locationMessage = screen.Q<Label>("location-message");
            hideMessage = screen.schedule.Execute(() => locationMessage.style.display = DisplayStyle.None);
            ResetLocationButton();
            marker.style.display = DisplayStyle.None;
            status = screen.Q<Label>("map-status");
            scale = screen.Q<Label>("scale");
            view = Restore();
            store = new MapStore(Path.Combine(Application.persistentDataPath, "Map", "v1"), lifetime.Token);
            menu.style.display = DisplayStyle.None;
            screen.style.display = DisplayStyle.Flex;
            zoomIn.clicked += ZoomIn;
            zoomOut.clicked += ZoomOut;
            retry.clicked += Retry;
            locate.clicked += Locate;
            viewport.RegisterCallback<GeometryChangedEvent>(Resize);
            viewport.RegisterCallback<PointerDownEvent>(Down);
            viewport.RegisterCallback<PointerMoveEvent>(Move);
            viewport.RegisterCallback<PointerUpEvent>(Up);
            viewport.RegisterCallback<PointerCancelEvent>(Cancel);
            viewport.RegisterCallback<PointerCaptureOutEvent>(Lost);
            viewport.RegisterCallback<WheelEvent>(Wheel);
            settle = viewport.schedule.Execute(Settled);
        }

        public void Dispose() {
            Save();
            settle.Pause();
            hideMessage.Pause();
            locationMessage.style.display = DisplayStyle.None;
            lifetime.Cancel();
            CloseGround();
            terrain.clicked -= ToggleGround;
            surface.clicked -= ToggleSurface;
            zoomIn.clicked -= ZoomIn;
            zoomOut.clicked -= ZoomOut;
            retry.clicked -= Retry;
            locate.clicked -= Locate;
            viewport.UnregisterCallback<GeometryChangedEvent>(Resize);
            viewport.UnregisterCallback<PointerDownEvent>(Down);
            viewport.UnregisterCallback<PointerMoveEvent>(Move);
            viewport.UnregisterCallback<PointerUpEvent>(Up);
            viewport.UnregisterCallback<PointerCancelEvent>(Cancel);
            viewport.UnregisterCallback<PointerCaptureOutEvent>(Lost);
            viewport.UnregisterCallback<WheelEvent>(Wheel);
            foreach (var cell in cells.Values) {
                cell.Dispose();
            }
            cells.Clear();
            ClearPrevious();
            lifetime.Dispose();
            screen.style.display = DisplayStyle.None;
            menu.style.display = DisplayStyle.Flex;
        }

        static MapViewport Restore() {
            try {
                var saved = JsonUtility.FromJson<MapViewport>(PlayerPrefs.GetString(VIEW));
                if (saved != null && saved.valid) {
                    return saved;
                }
            } catch (ArgumentException) {
                // Invalid preferences should not prevent opening the map.
            }
            return new MapViewport();
        }

        public void Pause() {
            lookup?.Cancel();
            Save();
        }

        void Save() {
            if (dirty) {
                PlayerPrefs.SetString(VIEW, JsonUtility.ToJson(view));
                PlayerPrefs.Save();
                dirty = false;
            }
        }

        void ResetLocationButton() {
            terrain.SetEnabled(true);
            locate.Localize("location.here");
            locate.SetEnabled(true);
        }

        async void Locate() {
            if (Application.platform != RuntimePlatform.Android) {
                Message("location.androidOnly");
                return;
            }
            locate.SetEnabled(false);
            terrain.SetEnabled(false);
            location = null;
            marker.style.display = DisplayStyle.None;
            locate.Localize("location.locating");
            locationMessage.style.display = DisplayStyle.None;
            var token = lifetime.Token;
            try {
                // The system permission dialog can itself pause Unity.
                if (!await MapLocation.RequestPermission(token)) {
                    if (!token.IsCancellationRequested) {
                        Message("location.permission");
                    }
                    return;
                }
                token.ThrowIfCancellationRequested();
                using var request = CancellationTokenSource.CreateLinkedTokenSource(token);
                lookup = request;
                var fix = await MapLocation.Locate(request.Token);
                request.Token.ThrowIfCancellationRequested();
                if (fix.status == MapLocation.Status.Found) {
                    // A cached centre works offline. A 404 keeps the current map usable.
                    var centre = view.TileAt(fix.east, fix.north);
                    var photo = await store.Photo(centre, view.tileSize, request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    if (photo == null) {
                        Message("location.noCoverage");
                        return;
                    }
                    ClearPrevious();
                    location = fix;
                    view.east = fix.east;
                    view.north = fix.north;
                    Changed();
                    Message("location.accuracy", fix.accuracy);
                } else if (fix.status == MapLocation.Status.Disabled) {
                    Message("location.disabled");
                } else {
                    Message("location.noFix");
                }
            } catch (OperationCanceledException) {
                // App paused or the map closed during lookup.
            } catch (AndroidJavaException) {
                if (!token.IsCancellationRequested) {
                    Message("location.unavailable");
                }
            } catch (Exception) {
                if (!token.IsCancellationRequested && lookup?.IsCancellationRequested != true) {
                    Message("location.mapUnavailable");
                }
            } finally {
                lookup = null;
                if (!token.IsCancellationRequested) {
                    ResetLocationButton();
                }
            }
        }

        async void ToggleGround() {
            if (terrainLoad != null) {
                CloseGround();
                return;
            }

            terrainLoad = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            var token = terrainLoad.Token;
            // The zoom preview can temporarily clamp the displayed centre.
            double east = display.east;
            double north = display.north;
            string key = MapStore.GroundKey(display);
            screen.AddToClassList("terrain-open");
            locationMessage.style.display = DisplayStyle.None;
            retry.style.display = DisplayStyle.None;
            terrain.Localize("ground.close");
            groundStatus.Localize("ground.loading");
            try {
                var patch = await store.Ground(key, token);
                token.ThrowIfCancellationRequested();
                if (patch == null) {
                    CloseGround();
                    Message("ground.missing");
                    return;
                }
                if (!ground.Show(patch, MapLocation.Native(east, north, patch.epsg), store, key, token)) {
                    CloseGround();
                    Message("ground.missing");
                    return;
                }
                screen.AddToClassList("terrain-visible");
                zoomIn.SetEnabled(true);
                zoomOut.SetEnabled(true);
                credit.Localize("ground.credit");
                groundStatus.Localize("ground.range", patch.lowest, patch.highest);
            } catch (Exception) when (token.IsCancellationRequested) {
                return;
            } catch (Exception e) {
                Debug.LogWarning(e.Message);
                CloseGround();
                Message("ground.unavailable");
                return;
            }

            try {
                var image = await store.GroundImage(key, token);
                token.ThrowIfCancellationRequested();
                try {
                    ground.SetPhoto(image);
                } catch (InvalidDataException) {
                    store.DiscardGroundImage(key);
                    throw;
                }
                surface.Localize("ground.snow");
                screen.AddToClassList("has-photo");
            } catch (Exception) when (token.IsCancellationRequested) {
                // Back to the map before the optional aerial photo arrived.
            } catch (Exception e) {
                Debug.LogWarning(e.Message);
                Message("ground.noPhoto");
            }
        }

        void ToggleSurface() {
            ground.ToggleSurface();
            surface.Localize(ground.snow ? "ground.aerial" : "ground.snow");
        }

        void CloseGround() {
            if (terrainLoad == null) {
                return;
            }
            terrainLoad.Cancel();
            terrainLoad.Dispose();
            terrainLoad = null;
            ground.Hide();
            screen.RemoveFromClassList("terrain-open");
            screen.RemoveFromClassList("terrain-visible");
            screen.RemoveFromClassList("has-photo");
            locationMessage.style.display = DisplayStyle.None;
            credit.Localize("map.credit");
            terrain.Localize("ground.open");
            if (!lifetime.IsCancellationRequested) {
                LayoutTiles();
                Pump();
            }
        }

        void Message(string key, params object[] arguments) {
            locationMessage.Localize(key, arguments);
            locationMessage.style.display = DisplayStyle.Flex;
            hideMessage.ExecuteLater(5000);
        }

        void Down(PointerDownEvent e) {
            if (e.button != 0 || second != -1) {
                return;
            }
            if (first == -1) {
                first = e.pointerId;
                a = e.localPosition;
            } else if (first != e.pointerId) {
                second = e.pointerId;
                b = e.localPosition;
            }
            viewport.CapturePointer(e.pointerId);
        }

        void Move(PointerMoveEvent e) {
            if (e.pointerId != first && e.pointerId != second) {
                return;
            }
            Vector2 point = e.localPosition;
            if (second == -1) {
                Change(a, point, 1);
                a = point;
            } else {
                var previous = (a + b) * 0.5f;
                float distance = Vector2.Distance(a, b);
                if (e.pointerId == first) {
                    a = point;
                } else {
                    b = point;
                }
                float ratio = Mathf.Max(5, Vector2.Distance(a, b)) / Mathf.Max(5, distance);
                Change(previous, (a + b) * 0.5f, ratio);
            }
        }

        void Up(PointerUpEvent e) => Release(e.pointerId);
        void Cancel(PointerCancelEvent e) => Release(e.pointerId);
        void Lost(PointerCaptureOutEvent e) => Release(e.pointerId);

        void Release(int pointer) {
            if (pointer == first) {
                first = second;
                a = b;
            } else if (pointer != second) {
                return;
            }
            second = -1;
            if (viewport.HasPointerCapture(pointer)) {
                viewport.ReleasePointer(pointer);
            }
        }

        void Wheel(WheelEvent e) {
            Change(e.localMousePosition, e.localMousePosition, Mathf.Exp(-e.delta.y * 0.08f));
            e.StopPropagation();
        }

        void ZoomIn() => Zoom(1.6f);
        void ZoomOut() => Zoom(1 / 1.6f);

        void Zoom(float factor) {
            var centre = viewport.contentRect.center;
            Change(centre, centre, factor);
        }

        void Change(Vector2 from, Vector2 to, float zoom) {
            if (terrainLoad != null) {
                if (ground.visible) {
                    ground.Orbit(to - from, zoom);
                }
                return;
            }
            if (zoom == 1) {
                loadedArea = null;
            } else if (loadedArea == null && cells.Count > 0) {
                var tiles = view.Visible(viewport.contentRect.size);
                bool complete = true;
                foreach (var cell in cells.Values) {
                    if (cell.state != State.Ready) {
                        complete = false;
                        break;
                    }
                }
                if (complete) {
                    loadedArea = new RectInt(tiles.min * grid, tiles.size * grid);
                }
            }
            view.Move(viewport.contentRect.size, from, to, zoom);
            Changed();
        }

        void Changed() {
            moving = true;
            dirty = true;
            LayoutTiles();
            // Avoid requesting new blocks for terrain merely crossed during a gesture.
            settle.ExecuteLater(150);
        }

        void Resize(GeometryChangedEvent e) {
            loadedArea = null;
            var safe = Screen.safeArea;
            float factor = e.newRect.height / Mathf.Max(1, Screen.height);
            screen.style.paddingTop = (Screen.height - safe.yMax) * factor;
            screen.style.paddingBottom = safe.yMin * factor;
            LayoutTiles();
            Pump();
        }

        void Settled() {
            moving = false;
            Save();
            LayoutTiles();
            Pump();
        }

        void ClearPrevious() {
            foreach (var cell in previous.Values) {
                cell.Dispose();
            }
            previous.Clear();
            loadedArea = null;
        }

        static void Position(Cell cell, Rect rect) {
            var style = cell.image.style;
            style.left = rect.x;
            style.top = rect.y;
            style.width = rect.width;
            style.height = rect.height;
        }

        void LayoutTiles() {
            if (ground.visible) {
                return;
            }
            Vector2 size = viewport.contentRect.size;
            if (!(size.x > 0 && size.y > 0)) {
                return;
            }
            var visible = view.Visible(size);
            display.Preview(view, size, loadedArea);
            removed.Clear();
            foreach (var entry in cells) {
                if (grid != view.tileSize || !visible.Contains(entry.Key)) {
                    removed.Add(entry.Key);
                }
            }
            foreach (var key in removed) {
                var cell = cells[key];
                if (cell.state == State.Ready && (grid != view.tileSize || loadedArea.HasValue)) {
                    previous.Add((key, grid), cell);
                } else {
                    cell.Dispose();
                }
                cells.Remove(key);
            }
            expired.Clear();
            foreach (var entry in previous) {
                var rect = display.Bounds(entry.Key.key, size, entry.Key.grid);
                if (!loadedArea.HasValue && !rect.Overlaps(viewport.contentRect)) {
                    expired.Add(entry.Key);
                } else {
                    Position(entry.Value, rect);
                }
            }
            foreach (var key in expired) {
                previous[key].Dispose();
                previous.Remove(key);
            }
            grid = view.tileSize;
            foreach (var key in visible.allPositionsWithin) {
                if (!cells.TryGetValue(key, out var cell)) {
                    if (previous.Remove((key, grid), out cell)) {
                        cell.image.BringToFront();
                    } else {
                        cell = new Cell();
                        cell.image.AddToClassList("map-tile");
                        viewport.Add(cell.image);
                    }
                    cells.Add(key, cell);
                }
                Position(cell, display.Bounds(key, size, grid));
            }

            double units = display.MetresPerPoint(size);
            if (location is { } fix) {
                marker.style.left = (float)(size.x * 0.5 + (fix.east - display.east) / units);
                marker.style.top = (float)(size.y * 0.5 - (fix.north - display.north) / units);
                marker.style.display = DisplayStyle.Flex;
            }
            int metres = display.ScaleMetres(size);
            scale.style.width = (float)(metres / units);
            if (metres != scaleMetres) {
                scaleMetres = metres;
                scale.Localize(metres >= 1000 ? "map.kilometres" : "map.metres", metres >= 1000 ? metres / 1000 : metres);
            }
            zoomIn.SetEnabled(view.span > MapViewport.MIN_SPAN);
            zoomOut.SetEnabled(view.span < MapViewport.MAX_SPAN);
        }

        void Retry() {
            foreach (var cell in cells.Values) {
                if (cell.state == State.Failed) {
                    cell.state = State.Waiting;
                }
            }
            Pump();
        }

        void Pump() {
            if (moving || lifetime.IsCancellationRequested || cells.Count == 0) {
                return;
            }
            int loading = 0, failed = 0, missing = 0;
            foreach (var cell in cells.Values) {
                switch (cell.state) {
                    case State.Loading:
                        loading++;
                        break;
                    case State.Failed:
                        failed++;
                        break;
                    case State.Empty:
                        missing++;
                        break;
                }
            }
            while (loading < LOAD_LIMIT) {
                Vector2Int next = default;
                double best = double.MaxValue;
                foreach (var entry in cells) {
                    if (entry.Value.state != State.Waiting) {
                        continue;
                    }
                    double dx = (entry.Key.x + 0.5) * grid - view.east;
                    double dy = (entry.Key.y + 0.5) * grid - view.north;
                    double distance = dx * dx + dy * dy;
                    if (distance < best) {
                        best = distance;
                        next = entry.Key;
                    }
                }
                if (best == double.MaxValue) {
                    break;
                }
                loading++;
                Load(next, cells[next]);
            }
            if (loading == 0 && (loadedArea.HasValue || previous.Count > 0)) {
                if (failed == 0) {
                    ClearPrevious();
                } else {
                    loadedArea = null;
                }
                LayoutTiles();
            }
            retry.style.display = terrainLoad == null && failed > 0 && loading == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (loading > 0) {
                status.Localize("map.loading");
            } else if (failed > 0) {
                status.Localize("map.unavailable");
            } else if (missing == cells.Count) {
                status.Localize("map.noCoverage");
            } else if (store.downloads == 0) {
                status.Localize("map.saved");
            } else {
                status.Localize("map.tiles", store.downloads);
            }
        }

        async void Load(Vector2Int key, Cell cell) {
            cell.state = State.Loading;
            var token = cell.visible.Token;
            Texture2D texture = null;
            try {
                // Cached coverage holes and errors can complete synchronously inside Pump.
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                var bytes = await store.Photo(key, grid, token);
                token.ThrowIfCancellationRequested();
                if (bytes == null) {
                    cell.state = State.Empty;
                    return;
                }
                texture = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
                if (!texture.LoadImage(bytes, true) || texture.width != 512 || texture.height != 512) {
                    store.DiscardPhoto(key, grid);
                    throw new InvalidDataException("Invalid aerial texture.");
                }
                cell.image.image = texture;
                texture = null;
                cell.state = State.Ready;
            } catch (Exception) when (token.IsCancellationRequested) {
                // The tile left the viewport or the map closed.
            } catch (Exception) {
                cell.state = State.Failed;
            } finally {
                if (texture != null) {
                    Object.Destroy(texture);
                }
                if (!token.IsCancellationRequested) {
                    Pump();
                }
            }
        }
    }
}
