using System;
using UnityEngine;
using UnityEngine.Localization;

namespace Slothsoft.SnowGlobe.Updates {
    sealed class AndroidInstaller : IDisposable {
        readonly AndroidJavaClass bridge;
        readonly AndroidJavaClass download;
        readonly AndroidJavaObject activity;

        public AndroidInstaller() {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge = new AndroidJavaClass("net.slothsoft.snowglobe.updates.Installer");
            download = new AndroidJavaClass("net.slothsoft.snowglobe.updates.UpdateDownload");
        }

        public string installedBuild => bridge.CallStatic<string>("installedBuild", activity);
        public string pending => download.CallStatic<string>("pending", activity);
        public int progress => download.CallStatic<int>("progress", activity);
        public bool canInstall => bridge.CallStatic<bool>("canInstall", activity);
        public string status => bridge.CallStatic<string>("getStatus");

        public void OpenSettings() => bridge.CallStatic("openSettings", activity);
        public void Download(BuildIndex.Offer offer) {
            // WorkManager may keep running after Unity exits. Save a snapshot with the job.
            string Translate(string key, params object[] arguments) =>
                new LocalizedString(LocalizedText.TABLE, key).GetLocalizedString(arguments);

            download.CallStatic("start", activity, offer.identity, offer.url, offer.sizeBytes,
                Translate("notification.channel"), Translate("notification.title", offer.identity),
                Translate("update.progress"), Translate("notification.install"),
                Translate("notification.retry"), Translate("notification.failed"));
        }

        public void Cancel() => download.CallStatic("cancel", activity);
        public void Install() => download.CallStatic("install", activity);

        public void Dispose() {
            activity.Dispose();
            download.Dispose();
            bridge.Dispose();
        }
    }
}
