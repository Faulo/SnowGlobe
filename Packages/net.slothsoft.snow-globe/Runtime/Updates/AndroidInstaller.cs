using System;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Updates {
    sealed class AndroidInstaller : IDisposable {
        readonly AndroidJavaClass bridge;
        readonly AndroidJavaObject activity;

        public AndroidInstaller() {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge = new AndroidJavaClass("net.slothsoft.snowglobe.updates.Installer");
        }

        public string installedBuild => bridge.CallStatic<string>("installedBuild", activity);
        public string downloadPath => bridge.CallStatic<string>("downloadPath", activity);
        public bool canInstall => bridge.CallStatic<bool>("canInstall", activity);
        public string status => bridge.CallStatic<string>("getStatus");

        public void OpenSettings() => bridge.CallStatic("openSettings", activity);
        public void Install(BuildIndex.Offer offer) => bridge.CallStatic("install", activity, offer.identity, offer.sizeBytes);

        public void Dispose() {
            activity.Dispose();
            bridge.Dispose();
        }
    }
}
