using System;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Editor {
    sealed class TerrainPreview : EditorWindow {
        [SerializeField] private string endpoint = "https://snow-globe.ddev.site/Terrain";
        [SerializeField] private int east = 355250;
        [SerializeField] private int north = 5587000;
        [SerializeField] private bool buildings = true;

        PreviewRenderUtility preview;
        Material ground;
        Material roofs;
        Material walls;
        TerrainSample sample;
        CancellationTokenSource request;
        string message = "Load two adjacent 250 m tiles from the local server.";
        Vector2 angles = new(40, -15);
        float distance = 690;

        [MenuItem("Window/SnowGlobe/Terrain Preview")]
        static void Open() => GetWindow<TerrainPreview>("SnowGlobe terrain");

        void OnEnable() {
            minSize = new Vector2(365, 285);
            preview = new PreviewRenderUtility();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            ground = new Material(shader);
            roofs = new Material(shader) { color = new Color(1, 0.78f, 0.32f) };
            walls = new Material(shader) { color = new Color(0.35f, 0.85f, 1) };
        }

        void OnDisable() {
            request?.Cancel();
            preview.Cleanup();
            sample?.Dispose();
            sample = null;
            DestroyImmediate(ground);
            DestroyImmediate(roofs);
            DestroyImmediate(walls);
        }

        async void Load() {
            using var loading = new CancellationTokenSource();
            request = loading;
            message = "Loading terrain…";
            try {
                var next = await TerrainSample.Load(endpoint, east, north, loading.Token, status => {
                    if (this && !loading.IsCancellationRequested) {
                        message = status;
                        Repaint();
                    }
                });
                sample?.Dispose();
                sample = next;
                ground.mainTexture = next.photo;
                message = $"{east}_{north} + east   ·   {next.buildingCount} buildings   ·   Drag to orbit, scroll to zoom";
            } catch (OperationCanceledException) when (loading.IsCancellationRequested) {
                message = "Stopped waiting for terrain.";
            } catch (Exception exception) {
                sample?.Dispose();
                sample = null;
                message = exception.GetBaseException().Message;
            } finally {
                request = null;
                if (this) {
                    Repaint();
                }
            }
        }

        void OnGUI() {
            using (new EditorGUI.DisabledScope(request != null)) {
                endpoint = EditorGUILayout.TextField("Catalogue", endpoint);
                using (new EditorGUILayout.HorizontalScope()) {
                    GUILayout.Label("UTM 33N", GUILayout.Width(65));
                    east = EditorGUILayout.IntField(east);
                    north = EditorGUILayout.IntField(north);
                    if (GUILayout.Button("Load", GUILayout.Width(70))) {
                        Load();
                    }
                }
            }
            if (request != null && GUILayout.Button("Stop waiting")) {
                request.Cancel();
            }
            buildings = EditorGUILayout.Toggle("Building outlines", buildings);
            GUILayout.Label(message, EditorStyles.wordWrappedLabel);
            var rect = GUILayoutUtility.GetRect(1, 10000, 1, 10000);
            if (sample != null) {
                Draw(rect);
            }
            if (GUILayout.Button("GeoSN · dl-de/by-2-0 · Data adapted for SnowGlobe", EditorStyles.linkLabel)) {
                Application.OpenURL("https://www.govdata.de/dl-de/by-2-0");
            }
        }

        void Draw(Rect rect) {
            var input = Event.current;
            if (rect.Contains(input.mousePosition)) {
                if (input.type == EventType.MouseDrag) {
                    angles.x = Mathf.Clamp(angles.x + input.delta.y * 0.3f, 5, 90);
                    angles.y += input.delta.x * 0.4f;
                    input.Use();
                    Repaint();
                } else if (input.type == EventType.ScrollWheel) {
                    distance = Mathf.Clamp(distance * Mathf.Exp(input.delta.y * 0.05f), 55, 1400);
                    input.Use();
                    Repaint();
                }
            }
            if (input.type != EventType.Repaint || rect.height < 2 || rect.width < 2) {
                return;
            }
            var rotation = Quaternion.Euler(angles.x, angles.y, 0);
            preview.camera.transform.SetPositionAndRotation(sample.ground.bounds.center - rotation * Vector3.forward * distance, rotation);
            preview.camera.nearClipPlane = 0.5f;
            preview.camera.farClipPlane = 2500;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(0.05f, 0.08f, 0.15f);
            preview.BeginPreview(rect, GUIStyle.none);
            try {
                preview.DrawMesh(sample.ground, Matrix4x4.identity, ground, 0);
                if (buildings) {
                    preview.DrawMesh(sample.outlines, Matrix4x4.identity, walls, 0);
                    preview.DrawMesh(sample.outlines, Matrix4x4.identity, roofs, 1);
                }
                preview.Render(true);
            } finally {
                preview.EndAndDrawPreview(rect);
            }
        }
    }
}
