using System;
using System.IO;
using Slothsoft.SnowGlobe.Map;
using Slothsoft.SnowGlobe.Updates;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace Slothsoft.SnowGlobe.Menu {
    [DefaultExecutionOrder(100)]
    sealed class MainMenu : MonoBehaviour {
        [SerializeField] private UIDocument document;
        [SerializeField] private Texture2D landscape;

        Label status;
        Button main;
        Button develop;
        Button action;
        Button cancel;
        Button explore;
        Button back;
        MapView map;
        VisualElement branches;
        AndroidInstaller installer;
        string installedBranch;
        int installedNumber;
        string selected;
        BuildIndex.Offer offer;
        UnityWebRequest request;
        bool cancelled;
        bool awaitingSettings;
        string pending;

        static string Text(string english, string german) => Application.systemLanguage == SystemLanguage.German ? german : english;

        void Awake() {
            if (Application.platform == RuntimePlatform.Android) {
                installer = new AndroidInstaller();
            }
            string[] identity = (installer?.installedBuild ?? "main/0").Split('/');
            installedBranch = identity[0];
            installedNumber = int.Parse(identity[1]);
        }

        void OnEnable() {
            var root = document.rootVisualElement;
            root.Q("landscape").style.backgroundImage = landscape;
            string label = installedNumber == 0 ? Text("Local", "Lokal") : $"#{installedNumber}";
            root.Q<Label>("installed").text = $"{installedBranch}  /  {label}";
            status = root.Q<Label>("status");
            branches = root.Q("branches");
            main = root.Q<Button>("main");
            develop = root.Q<Button>("develop");
            action = root.Q<Button>("action");
            cancel = root.Q<Button>("cancel");
            explore = root.Q<Button>("explore");
            back = root.Q<Button>("back");
            explore.text = Text("Explore map", "Karte öffnen");
            back.text = Text("Menu", "Menü");
            explore.clicked += OpenMap;
            back.clicked += CloseMap;
            cancel.text = Text("Cancel", "Abbrechen");
            main.clicked += SelectMain;
            develop.clicked += SelectDevelop;
            action.clicked += Proceed;
            cancel.clicked += Cancel;
            Select(installedBranch);
            pending = installer?.pending;
            if (!string.IsNullOrEmpty(pending)) {
                WatchDownload();
            }
        }

        void OnDisable() {
            explore.clicked -= OpenMap;
            back.clicked -= CloseMap;
            CloseMap();
            main.clicked -= SelectMain;
            develop.clicked -= SelectDevelop;
            action.clicked -= Proceed;
            cancel.clicked -= Cancel;
            CancelInvoke(nameof(PollDownload));
            request?.Abort();
        }

        void OnDestroy() => installer?.Dispose();

        void OpenMap() {
            if (map == null) {
                map = new MapView(document.rootVisualElement);
            }
        }

        void CloseMap() {
            map?.Dispose();
            map = null;
        }

        void OnApplicationPause(bool paused) {
            if (paused) {
                map?.Pause();
            }
        }

        void SelectMain() => Select("main");
        void SelectDevelop() => Select("develop");

        void Select(string branch) {
            selected = branch;
            main.EnableInClassList("selected", branch == "main");
            develop.EnableInClassList("selected", branch == "develop");
            ResetMenu();
        }

        void ResetMenu(string message = null) {
            offer = null;
            awaitingSettings = false;
            bool switching = selected != installedBranch;
            string prompt = switching ? Text("Switch branch", "Branch wechseln") : Text("Check for updates", "Nach Updates suchen");
            Show(message ?? Text("Update branch", "Update-Branch"), prompt, false);
        }

        void Show(string message, string button = null, bool cancellable = true) {
            status.text = message;
            action.text = button;
            action.style.display = button == null ? DisplayStyle.None : DisplayStyle.Flex;
            cancel.style.display = cancellable ? DisplayStyle.Flex : DisplayStyle.None;
            branches.style.display = !cancellable && button != null ? DisplayStyle.Flex : DisplayStyle.None;
            explore.style.display = branches.style.display;
        }

        void Cancel() {
            if (!string.IsNullOrEmpty(pending)) {
                CancelInvoke(nameof(PollDownload));
                installer.Cancel();
                pending = null;
                Select(installedBranch);
            } else if (request != null) {
                cancelled = true;
                request.Abort();
            } else {
                ResetMenu();
            }
        }

        async void Proceed() {
            cancelled = false;
            try {
                if (offer == null && string.IsNullOrEmpty(pending)) {
                    await Check();
                } else if (installer == null) {
                    ResetMenu(Text("Install on Android only.", "Installation nur unter Android."));
                } else if (!installer.canInstall) {
                    awaitingSettings = true;
                    installer.OpenSettings();
                } else if (string.IsNullOrEmpty(pending)) {
                    installer.Download(offer);
                    pending = offer.identity;
                    WatchDownload();
                } else {
                    installer.Install();
                    pending = null;
                    await WaitForInstall();
                }
            } catch (Exception) {
                ResetMenu(cancelled ? null : Text("Update failed. Please try again.", "Update fehlgeschlagen. Erneut versuchen."));
            } finally {
                request = null;
            }
        }

        async Awaitable Check() {
            Show(Text("Checking…", "Suche läuft…"));
            using var check = UnityWebRequest.Get(BuildIndex.URL);
            request = check;
            check.redirectLimit = 0;
            check.timeout = 20;
            await check.SendWebRequest();
            request = null;
            if (cancelled || check.responseCode != 200) {
                throw new IOException();
            }
            if (!BuildIndex.TryFind(check.downloadHandler.text, selected, installedBranch, installedNumber, out offer)) {
                ResetMenu(Text($"No builds for {selected}.", $"Keine Builds für {selected}."));
            } else if (offer == null) {
                ResetMenu(Text("You're up to date.", "Du bist auf dem neuesten Stand."));
            } else {
                ShowOffer();
            }
        }

        void OnApplicationFocus(bool focus) {
            if (focus && awaitingSettings) {
                awaitingSettings = false;
                ShowOffer();
            }
        }

        void ShowOffer() {
            string target = (offer?.identity ?? pending).Replace("/", "  #");
            if (installer != null && !installer.canInstall) {
                Show(Text($"Allow SnowGlobe to install {target}.", $"Installation von {target} erlauben."), Text("Open settings", "Einstellungen öffnen"));
            } else if (offer != null) {
                Show($"{target}   ·   {offer.sizeBytes / 1000000f:F1} MB", Text("Download", "Herunterladen"));
            } else {
                Show(target, Text("Install", "Installieren"));
            }
        }

        void WatchDownload() {
            offer = null;
            Show(Text("Downloading…", "Download läuft…"));
            InvokeRepeating(nameof(PollDownload), 0, 0.4f);
        }

        void PollDownload() {
            try {
                int percent = installer.progress;
                if (percent == 100) {
                    CancelInvoke(nameof(PollDownload));
                    ShowOffer();
                } else if (percent == -1) {
                    status.text = Text("Waiting for download…", "Warte auf Download…");
                } else if (percent < 0) {
                    throw new IOException();
                } else {
                    status.text = $"Download   {percent} %";
                }
            } catch (Exception) {
                Cancel();
                ResetMenu(Text("Download failed. Please try again.", "Download fehlgeschlagen. Erneut versuchen."));
            }
        }

        async Awaitable WaitForInstall() {
            Show(Text("Verifying APK…", "APK wird geprüft…"), null, false);
            while (true) {
                await Awaitable.WaitForSecondsAsync(0.3f);
                switch (installer.status) {
                    case "checking":
                        continue;
                    case "installing":
                        status.text = Text("Confirm in Android.", "In Android bestätigen.");
                        continue;
                    case "installed":
                        ResetMenu(Text("Update installed.", "Update installiert."));
                        return;
                    case "cancelled":
                        ResetMenu(Text("Installation cancelled.", "Installation abgebrochen."));
                        return;
                    case "rejected":
                        ResetMenu(Text("APK verification failed.", "APK-Prüfung fehlgeschlagen."));
                        return;
                    default:
                        throw new IOException();
                }
            }
        }
    }
}
