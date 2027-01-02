using System;
using UnityEngine;
using UnityEngine.Android;

namespace Slothsoft.SnowGlobe.Map {
    // One saved reading, independent of the last place the player chose to view.
    sealed class LocationTracker {
        [Serializable]
        struct Reading {
            public double latitude;
            public double longitude;
            public double accuracy;
            public long time;
        }

        readonly string key;
        AndroidJavaObject listener;
        long lastTime;
        public MapLocation.Fix? latest { get; private set; }

        public LocationTracker(string key = "SnowGlobe.Location.v1") {
            this.key = key;
            if (PlayerPrefs.HasKey(key)) {
                try {
                    Accept(JsonUtility.FromJson<Reading>(PlayerPrefs.GetString(key)));
                } catch (ArgumentException) {
                    // A corrupt preference must not prevent a new fix.
                }
            }
        }

        public void Resume() {
            if (listener != null || !Permission.HasUserAuthorizedPermission(Permission.CoarseLocation)) {
                return;
            }
            try {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                listener = new AndroidJavaObject("net.slothsoft.snowglobe.MapLocation", activity);
            } catch (AndroidJavaException e) {
                Debug.LogWarning(e.Message);
            }
        }

        public bool Poll() {
            if (listener == null) {
                return false;
            }
            try {
                return Update(listener.Call<double[]>("take"));
            } catch (AndroidJavaException e) {
                Debug.LogWarning(e.Message);
                Stop();
                return false;
            }
        }

        public void Stop() {
            if (listener == null) {
                return;
            }
            try {
                listener.Call("stop");
            } catch (AndroidJavaException e) {
                Debug.LogWarning(e.Message);
            } finally {
                listener.Dispose();
                listener = null;
            }
        }

        internal bool Update(double[] values) {
            if (values == null || values.Length != 4) {
                return false;
            }
            var reading = new Reading {
                latitude = values[0],
                longitude = values[1],
                accuracy = values[2],
                time = (long)values[3]
            };
            if (!Accept(reading)) {
                return false;
            }
            PlayerPrefs.SetString(key, JsonUtility.ToJson(reading));
            PlayerPrefs.Save();
            return true;
        }

        bool Accept(Reading reading) {
            // A provider can return an older last-known fix on resume. Never expire a good fix.
            if (reading.time <= lastTime || !double.IsFinite(reading.accuracy) || reading.accuracy < 0) {
                return false;
            }
            var fix = MapLocation.Project(reading.latitude, reading.longitude, reading.accuracy);
            if (fix.status != MapLocation.Status.Found) {
                return false;
            }
            lastTime = reading.time;
            latest = fix;
            return true;
        }
    }
}
