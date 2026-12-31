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
        readonly Label status;
        readonly Label scale;
        readonly MapViewport view;
        readonly MapStore store;
        readonly CancellationTokenSource lifetime = new();
        readonly Dictionary<Vector2Int, Cell> cells = new();
        readonly List<Vector2Int> removed = new();
        readonly IVisualElementScheduledItem settle;
        int first = -1;
        int second = -1;
        Vector2 a;
        Vector2 b;
        bool moving;
        bool dirty;
        int scaleMetres;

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

        static string Text(string english, string german) => Application.systemLanguage == SystemLanguage.German ? german : english;

        public MapView(VisualElement root) {
            menu = root.Q("landscape");
            screen = root.Q("map");
            viewport = screen.Q("viewport");
            zoomIn = screen.Q<Button>("zoom-in");
            zoomOut = screen.Q<Button>("zoom-out");
            retry = screen.Q<Button>("retry");
            status = screen.Q<Label>("map-status");
            scale = screen.Q<Label>("scale");
            screen.Q<Label>("credit").text = Text("GeoSN · dl-de/by-2-0 · adapted", "GeoSN · dl-de/by-2-0 · bearbeitet");
            view = Restore();
            store = new MapStore(Path.Combine(Application.persistentDataPath, "Map", "v1"), lifetime.Token);
            menu.style.display = DisplayStyle.None;
            screen.style.display = DisplayStyle.Flex;
            zoomIn.clicked += ZoomIn;
            zoomOut.clicked += ZoomOut;
            retry.clicked += Retry;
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
            lifetime.Cancel();
            zoomIn.clicked -= ZoomIn;
            zoomOut.clicked -= ZoomOut;
            retry.clicked -= Retry;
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

        public void Save() {
            if (dirty) {
                PlayerPrefs.SetString(VIEW, JsonUtility.ToJson(view));
                PlayerPrefs.Save();
                dirty = false;
            }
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
            view.Move(viewport.contentRect.size, from, to, zoom);
            moving = true;
            dirty = true;
            LayoutTiles();
            // Avoid requesting new blocks for terrain merely crossed during a gesture.
            settle.ExecuteLater(150);
        }

        void Resize(GeometryChangedEvent e) {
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

        void LayoutTiles() {
            Vector2 size = viewport.contentRect.size;
            if (!(size.x > 0 && size.y > 0)) {
                return;
            }
            var visible = view.Visible(size);
            removed.Clear();
            foreach (var entry in cells) {
                if (!visible.Contains(entry.Key)) {
                    removed.Add(entry.Key);
                }
            }
            foreach (var key in removed) {
                cells[key].Dispose();
                cells.Remove(key);
            }
            foreach (var key in visible.allPositionsWithin) {
                if (!cells.TryGetValue(key, out var cell)) {
                    cell = new Cell();
                    cells.Add(key, cell);
                    cell.image.AddToClassList("map-tile");
                    viewport.Add(cell.image);
                }
                var rect = view.Bounds(key, size);
                var style = cell.image.style;
                style.left = rect.x;
                style.top = rect.y;
                style.width = rect.width;
                style.height = rect.height;
            }

            double units = view.MetresPerPoint(size);
            int metres = units * 100 >= 100 ? 100 : units * 100 >= 50 ? 50 : units * 100 >= 20 ? 20 : 10;
            scale.style.width = (float)(metres / units);
            if (metres != scaleMetres) {
                scaleMetres = metres;
                scale.text = $"{metres} m";
            }
            zoomIn.SetEnabled(view.span > 80);
            zoomOut.SetEnabled(view.span < 850);
        }

        void Retry() {
            store.Retry();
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
                    double dx = (entry.Key.x + 0.5) * MapViewport.TILE - view.east;
                    double dy = (entry.Key.y + 0.5) * MapViewport.TILE - view.north;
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
            retry.style.display = failed > 0 && loading == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            retry.text = Text("Retry", "Erneut");
            status.text = loading > 0 ? Text("Loading map…", "Karte lädt…")
                : failed > 0 ? Text("Tiles unavailable", "Kacheln fehlen")
                : missing == cells.Count ? Text("No coverage", "Keine Abdeckung")
                : store.downloads == 0 ? Text("Saved map", "Gespeichert")
                : store.downloads == 1 ? Text("1 tile downloaded", "1 Kachel geladen")
                : Text($"{store.downloads} tiles downloaded", $"{store.downloads} Kacheln geladen");
        }

        async void Load(Vector2Int key, Cell cell) {
            cell.state = State.Loading;
            var token = cell.visible.Token;
            Texture2D texture = null;
            try {
                // Cached coverage holes and errors can complete synchronously inside Pump.
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                var bytes = await store.Photo(key, token);
                token.ThrowIfCancellationRequested();
                if (bytes == null) {
                    cell.state = State.Empty;
                    cell.image.AddToClassList("empty");
                    return;
                }
                texture = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
                if (!texture.LoadImage(bytes, true) || texture.width != 512 || texture.height != 512) {
                    store.DiscardPhoto(key);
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
