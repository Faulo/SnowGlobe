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
        readonly VisualElement ride;
        int finger = -1;
        readonly VisualElement target;
        readonly Button zoomIn;
        readonly Button zoomOut;
        readonly Button retry;
        readonly Button locate;
        readonly Button terrain;
        readonly Button surface;
        readonly GroundView ground;
        readonly Label groundStatus;
        readonly Label position;
        readonly Label motion;
        readonly Label traffic;
        readonly MapStats stats;
        MapStats.Window previousSample;
        double sampleAt;
        CancellationTokenSource terrainLoad;
        enum Mode { Map, Loading, Descending, Following, Ascending }
        Mode mode;
        float progress;
        float yaw;
        readonly VisualElement marker;
        readonly Label locationMessage;
        readonly IVisualElementScheduledItem hideMessage;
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

        public MapView(VisualElement root, GroundView ground, MapLocation.Fix? latest, MapStats stats = null) {
            this.ground = ground;
            this.stats = stats ?? new MapStats();
            menu = root.Q("landscape");
            screen = root.Q("map");
            viewport = screen.Q("viewport");
            ride = screen.Q("ride-input");
            target = screen.Q("terrain-target");
            if (ground != null) {
                target.style.backgroundImage = Background.FromRenderTexture(ground.OpenMap());
            }
            zoomIn = screen.Q<Button>("zoom-in");
            zoomOut = screen.Q<Button>("zoom-out");
            retry = screen.Q<Button>("retry");
            locate = screen.Q<Button>("locate");
            terrain = screen.Q<Button>("terrain");
            surface = screen.Q<Button>("surface");
            groundStatus = screen.Q<Label>("ground-status");
            position = screen.Q<Label>("position");
            motion = screen.Q<Label>("motion");
            traffic = screen.Q<Label>("traffic");
            terrain.Localize("ground.open");
            terrain.clicked += ToggleGround;
            surface.clicked += ToggleSurface;
            marker = screen.Q("location-marker");
            locationMessage = screen.Q<Label>("location-message");
            hideMessage = screen.schedule.Execute(() => locationMessage.style.display = DisplayStyle.None);
            SetLocation(latest);
            status = screen.Q<Label>("map-status");
            scale = screen.Q<Label>("scale");
            view = Restore();
            store = new MapStore(Path.Combine(Application.persistentDataPath, "Map", "v1"), lifetime.Token, stats: this.stats);
            previousSample = new MapStats.Window(Time.unscaledTimeAsDouble - Time.unscaledDeltaTime, Time.frameCount - 1, this.stats.bytes);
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
            ride.RegisterCallback<PointerDownEvent>(RideDown);
            ride.RegisterCallback<PointerMoveEvent>(RideMove);
            ride.RegisterCallback<PointerUpEvent>(RideUp);
            ride.RegisterCallback<PointerCancelEvent>(RideCancel);
            ride.RegisterCallback<PointerCaptureOutEvent>(RideLost);
            settle = viewport.schedule.Execute(Settled);
        }

        public void Dispose() {
            CancelRide();
            if (mode == Mode.Following && ground != null && ground.hasTarget) {
                CentreOnBall();
            }
            Save();
            settle.Pause();
            hideMessage.Pause();
            locationMessage.style.display = DisplayStyle.None;
            lifetime.Cancel();
            CloseGround();
            target.style.backgroundImage = StyleKeyword.Null;
            if (ground != null) {
                ground.CloseMap();
            }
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
            ride.UnregisterCallback<PointerDownEvent>(RideDown);
            ride.UnregisterCallback<PointerMoveEvent>(RideMove);
            ride.UnregisterCallback<PointerUpEvent>(RideUp);
            ride.UnregisterCallback<PointerCancelEvent>(RideCancel);
            ride.UnregisterCallback<PointerCaptureOutEvent>(RideLost);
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
            CancelRide();
            Save();
        }

        void Save() {
            if (dirty) {
                PlayerPrefs.SetString(VIEW, JsonUtility.ToJson(view));
                PlayerPrefs.Save();
                dirty = false;
            }
        }

        public void SetLocation(MapLocation.Fix? latest) {
            location = latest;
            locate.SetEnabled(location.HasValue);
            PositionMarker(viewport.contentRect.size);
        }

        void PositionMarker(Vector2 size) {
            if (location is not { } fix || !(size.x > 0 && size.y > 0)) {
                marker.style.display = DisplayStyle.None;
                return;
            }
            double units = display.MetresPerPoint(size);
            double x = size.x * 0.5 + (fix.east - display.east) / units;
            double y = size.y * 0.5 - (fix.north - display.north) / units;
            if (x < 0 || y < 0 || x > size.x || y > size.y) {
                marker.style.display = DisplayStyle.None;
                return;
            }
            marker.style.left = (float)x;
            marker.style.top = (float)y;
            marker.style.display = DisplayStyle.Flex;
        }

        void Locate() {
            if (location is not { } fix || mode != Mode.Map) {
                return;
            }
            // A jump is final. Discard the old zoom constraint and request visible tiles normally.
            ClearPrevious();
            view.east = fix.east;
            view.north = fix.north;
            dirty = true;
            settle.Pause();
            Settled();
            Message("location.accuracy", fix.accuracy);
        }

        void CentreOnBall() {
            var point = ground.ballPoint;
            view.east = point.east;
            view.north = point.north;
            loadedArea = null;
            dirty = true;
        }

        bool AtBall() {
            var point = ground.ballPoint;
            return Math.Abs(point.east - display.east) < 0.001 && Math.Abs(point.north - display.north) < 0.001;
        }

        async void ToggleGround() {
            switch (mode) {
                case Mode.Loading:
                    CloseGround();
                    return;
                case Mode.Ascending:
                    Descend();
                    return;
                case Mode.Following:
                case Mode.Descending:
                    ReleaseRide();
                    ground.Suspend();
                    CentreOnBall();
                    yaw = ground.MapYaw();
                    mode = Mode.Ascending;
                    screen.RemoveFromClassList("following");
                    screen.RemoveFromClassList("has-photo");
                    terrain.Localize("ground.open");
                    Settled();
                    return;
            }

            // The zoom preview can temporarily clamp the displayed centre.
            if (terrainLoad != null && !AtBall()) {
                CloseGround();
            }
            settle.Pause();
            screen.AddToClassList("terrain-open");
            locationMessage.style.display = DisplayStyle.None;
            retry.style.display = DisplayStyle.None;
            terrain.Localize("ground.close");
            if (terrainLoad != null) {
                ground.ReturnToBall();
                Descend();
                return;
            }

            mode = Mode.Loading;
            terrainLoad = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            var token = terrainLoad.Token;
            double east = display.east;
            double north = display.north;
            string key = MapStore.GroundKey(display);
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
                groundStatus.Localize("ground.range", patch.lowest, patch.highest);
                Descend();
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
                screen.EnableInClassList("has-photo", mode == Mode.Following);
            } catch (Exception) when (token.IsCancellationRequested) {
                // Back to the map before the optional aerial photo arrived.
            } catch (Exception e) {
                Debug.LogWarning(e.Message);
                if (mode == Mode.Descending || mode == Mode.Following) {
                    Message("ground.noPhoto");
                }
            }
        }

        void ToggleSurface() {
            ground.ToggleSurface();
            surface.Localize(ground.snow ? "ground.aerial" : "ground.snow");
        }

        void Descend() {
            mode = Mode.Descending;
            yaw = ground.MapYaw();
            screen.AddToClassList("terrain-visible");
            terrain.Localize("ground.close");
        }

        public void Tick() {
            double now = Time.unscaledTimeAsDouble;
            if (now >= sampleAt) {
                UpdateStats(now);
                sampleAt = now + 0.5;
            }
            if (mode == Mode.Map || mode == Mode.Loading) {
                return;
            }
            if (mode == Mode.Following) {
                ground.Stream();
                return;
            }
            var size = viewport.contentRect.size;
            if (!(size.x > 0 && size.y > 0)) {
                return;
            }
            float direction = mode == Mode.Descending ? 1 : -1;
            progress = Mathf.Clamp01(progress + direction * Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 1.35f);
            float height = (float)(display.MetresPerPoint(size) * size.y);
            var frame = ground.Fly(progress, height, yaw);
            if (frame.opacity > 0) {
                viewport.style.scale = new Scale(new Vector3(frame.scale, frame.scale, 1));
            }
            viewport.style.opacity = frame.opacity;
            target.style.opacity = frame.marker;
            if (progress == 1) {
                mode = Mode.Following;
                screen.AddToClassList("following");
                screen.EnableInClassList("has-photo", ground.hasPhoto);
                ground.Resume();
            } else if (progress == 0) {
                ground.Park();
                ShowMap();
            }
        }

        void UpdateStats(double now) {
            bool riding = mode == Mode.Following;
            var point = riding ? ground.ballPoint : new MapLocation.Fix(MapLocation.Status.Found, display.east, display.north);
            if (MapLocation.TryGeographic(point.east, point.north, out double latitude, out double longitude)) {
                if (riding) {
                    position.Localize("stats.ball", latitude, longitude, ground.elevation);
                } else {
                    position.Localize("stats.position", latitude, longitude);
                }
            } else {
                position.Localize("stats.unavailable");
            }

            var sample = new MapStats.Window(now, Time.frameCount, stats.bytes);
            motion.Localize("stats.motion", riding ? ground.speed * 3.6f : 0, sample.FramesPerSecond(previousSample));
            traffic.Localize("stats.traffic", sample.MegabytesPerSecond(previousSample), sample.megabytes);
            previousSample = sample;
        }

        void CloseGround() {
            if (terrainLoad == null) {
                return;
            }
            terrainLoad.Cancel();
            terrainLoad.Dispose();
            terrainLoad = null;
            if (ground != null) {
                ground.Hide();
            }
            ShowMap();
        }

        void ShowMap() {
            mode = Mode.Map;
            progress = 0;
            viewport.style.scale = StyleKeyword.Null;
            viewport.style.opacity = StyleKeyword.Null;
            target.style.opacity = StyleKeyword.Null;
            screen.RemoveFromClassList("following");
            screen.RemoveFromClassList("terrain-open");
            screen.RemoveFromClassList("terrain-visible");
            screen.RemoveFromClassList("has-photo");
            locationMessage.style.display = DisplayStyle.None;
            terrain.Localize("ground.open");
            if (!lifetime.IsCancellationRequested) {
                Settled();
            }
        }

        void Message(string key, params object[] arguments) {
            locationMessage.Localize(key, arguments);
            locationMessage.style.display = DisplayStyle.Flex;
            hideMessage.ExecuteLater(5000);
        }

        Vector2 RidePoint(Vector3 point) => (Vector2)point / Mathf.Max(1, ride.contentRect.height);

        void RideDown(PointerDownEvent e) {
            if (mode != Mode.Following || finger != -1 || e.button != 0) {
                return;
            }
            finger = e.pointerId;
            ride.CapturePointer(finger);
            ground.controller.Press(RidePoint(e.localPosition), e.timestamp);
        }

        void RideMove(PointerMoveEvent e) {
            if (finger == e.pointerId) {
                ground.controller.Drag(RidePoint(e.localPosition), e.timestamp);
            }
        }

        void RideUp(PointerUpEvent e) {
            if (finger == e.pointerId) {
                ground.controller.Drag(RidePoint(e.localPosition), e.timestamp);
                ground.controller.Lift();
                ReleaseRide();
            }
        }

        void RideCancel(PointerCancelEvent e) {
            if (finger == e.pointerId) {
                CancelRide();
            }
        }

        void RideLost(PointerCaptureOutEvent e) {
            if (finger == e.pointerId) {
                CancelRide();
            }
        }

        public void CancelRide() {
            ReleaseRide();
            if (ground != null && ground.controller != null) {
                ground.controller.Cancel();
            }
        }

        void ReleaseRide() {
            int pointer = finger;
            finger = -1;
            if (pointer != -1 && ride.HasPointerCapture(pointer)) {
                ride.ReleasePointer(pointer);
            }
        }

        void Down(PointerDownEvent e) {
            if (mode != Mode.Map || e.button != 0 || second != -1) {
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
            if (mode != Mode.Map) {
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
            if (mode == Mode.Following || mode == Mode.Descending) {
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

            PositionMarker(size);
            double units = display.MetresPerPoint(size);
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
            retry.style.display = mode == Mode.Map && failed > 0 && loading == 0 ? DisplayStyle.Flex : DisplayStyle.None;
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
