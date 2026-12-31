using System;
using System.Globalization;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Updates {
    [Serializable]
    sealed class BuildIndex {
        const string HOST = "daniel-schulz.slothsoft.net";
        public const string URL = "https://" + HOST + "/Games/SnowGlobe/Builds";

        [Serializable]
        sealed class Entry {
            public string version = "";
            public long sizeBytes = 0;
            public string downloadUrl = "";
        }

        [SerializeField] Entry[] main;
        [SerializeField] Entry[] develop;

        internal sealed class Offer {
            public readonly string identity;
            public readonly string url;
            public readonly long sizeBytes;

            public Offer(string identity, string url, long sizeBytes) {
                this.identity = identity;
                this.url = url;
                this.sizeBytes = sizeBytes;
            }
        }

        public static bool TryFind(string json, string branch, string installedBranch, int installedNumber, out Offer offer) {
            offer = null;
            var index = JsonUtility.FromJson<BuildIndex>(json) ?? throw new FormatException();
            var entries = branch switch {
                "main" => index.main,
                "develop" => index.develop,
                _ => throw new ArgumentOutOfRangeException(nameof(branch)),
            };

            Entry latest = null;
            int number = 0;
            foreach (var entry in entries ?? Array.Empty<Entry>()) {
                if (entry != null && int.TryParse(entry.version, NumberStyles.None, CultureInfo.InvariantCulture, out int candidate) && candidate > number) {
                    latest = entry;
                    number = candidate;
                }
            }

            if (latest == null) {
                return false;
            }
            if (branch == installedBranch && number <= installedNumber) {
                return true;
            }

            // The website currently generates HTTP links behind its reverse proxy.
            // Rebuild on the trusted HTTPS origin before issuing any request.
            if (latest.sizeBytes <= 0 || !Uri.TryCreate(latest.downloadUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                || uri.Host != HOST || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0) {
                throw new FormatException();
            }
            offer = new Offer($"{branch}/{number}", $"https://{HOST}{uri.PathAndQuery}", latest.sizeBytes);
            return true;
        }
    }
}
