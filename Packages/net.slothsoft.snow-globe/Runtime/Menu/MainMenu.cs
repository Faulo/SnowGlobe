using System;
using System.IO;
using Slothsoft.SnowGlobe.Map;
using Slothsoft.SnowGlobe.Updates;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace Slothsoft.SnowGlobe.Menu {
    [DefaultExecutionOrder(100)]
    sealed class MainMenu : MonoBehaviour {
        [SerializeField] private UIDocument document;
        [SerializeField] private Texture2D landscape;
        [SerializeField] private GroundView ground;

        Label status;
        Button english;
        Button german;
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
            root.Q<Label>("installed").Localize(installedNumber == 0 ? "menu.local" : "menu.build", installedBranch, installedNumber);
            status = root.Q<Label>("status");
            english = root.Q<Button>("en");
            german = root.Q<Button>("de");
            english.clicked += SelectEnglish;
            german.clicked += SelectGerman;
            LocalizationSettings.SelectedLocaleChanged += ShowLanguage;
            ShowLanguage(LocalizationSettings.SelectedLocale);
            branches = root.Q("branches");
            main = root.Q<Button>("main");
            develop = root.Q<Button>("develop");
            action = root.Q<Button>("action");
            cancel = root.Q<Button>("cancel");
            explore = root.Q<Button>("explore");
            back = root.Q<Button>("back");
            main.text = main.name;
            develop.text = develop.name;
            explore.clicked += OpenMap;
            back.clicked += CloseMap;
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
            LocalizationSettings.SelectedLocaleChanged -= ShowLanguage;
            english.clicked -= SelectEnglish;
            german.clicked -= SelectGerman;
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

        void SelectEnglish() => SelectLanguage(english.name);
        void SelectGerman() => SelectLanguage(german.name);

        static void SelectLanguage(string code) {
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(code));
            PlayerPrefs.Save();
        }

        void ShowLanguage(Locale locale) {
            english.EnableInClassList("selected", locale.Identifier.Code == english.name);
            german.EnableInClassList("selected", locale.Identifier.Code == german.name);
        }

        void OpenMap() {
            if (map == null) {
                map = new MapView(document.rootVisualElement, ground);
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

        void ResetMenu(string message = "update.branch", params object[] arguments) {
            offer = null;
            awaitingSettings = false;
            bool switching = selected != installedBranch;
            string prompt = switching ? "update.switch" : "update.check";
            Show(message, prompt, false, arguments);
        }

        void Show(string message, string button = null, bool cancellable = true, params object[] arguments) {
            status.Localize(message, arguments);
            if (button != null) {
                action.Localize(button);
            }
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
                    ResetMenu("update.androidOnly");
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
                ResetMenu(cancelled ? "update.branch" : "update.failed");
            } finally {
                request = null;
            }
        }

        async Awaitable Check() {
            Show("update.checking");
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
                ResetMenu("update.noBuilds", selected);
            } else if (offer == null) {
                ResetMenu("update.current");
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
            string[] target = (offer?.identity ?? pending).Split('/');
            if (installer != null && !installer.canInstall) {
                Show("update.permission", "update.settings", true, target[0], target[1]);
            } else if (offer != null) {
                Show("update.offer", "update.download", true, target[0], target[1], offer.sizeBytes / 1000000f);
            } else {
                Show("update.target", "update.install", true, target[0], target[1]);
            }
        }

        void WatchDownload() {
            offer = null;
            Show("update.downloading");
            InvokeRepeating(nameof(PollDownload), 0, 0.4f);
        }

        void PollDownload() {
            try {
                int percent = installer.progress;
                if (percent == 100) {
                    CancelInvoke(nameof(PollDownload));
                    ShowOffer();
                } else if (percent == -1) {
                    status.Localize("update.waiting");
                } else if (percent < 0) {
                    throw new IOException();
                } else {
                    status.Localize("update.progress", percent);
                }
            } catch (Exception) {
                Cancel();
                ResetMenu("update.downloadFailed");
            }
        }

        async Awaitable WaitForInstall() {
            Show("update.verifying", null, false);
            while (true) {
                await Awaitable.WaitForSecondsAsync(0.3f);
                switch (installer.status) {
                    case "checking":
                        continue;
                    case "installing":
                        status.Localize("update.confirm");
                        continue;
                    case "installed":
                        ResetMenu("update.installed");
                        return;
                    case "cancelled":
                        ResetMenu("update.cancelled");
                        return;
                    case "rejected":
                        ResetMenu("update.rejected");
                        return;
                    default:
                        throw new IOException();
                }
            }
        }
    }
}
