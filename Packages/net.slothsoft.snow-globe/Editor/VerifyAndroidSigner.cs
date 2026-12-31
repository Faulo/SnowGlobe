using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Slothsoft.SnowGlobe.Editor {
    sealed class VerifyAndroidSigner : IPostprocessBuildWithReport {
        // First menu APK (main #19). A replacement CI container can generate a different debug key.
        const string CERTIFICATE = "f3a214082259633c9d8b02d8657b1de9f424b2607ea5c8742bad234df70a6bfe";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report) {
            var summary = report.summary;
            if (summary.platform != BuildTarget.Android || Path.GetFileName(summary.outputPath) != "build-android.apk") {
                return;
            }

            string android = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer");
            string signer = Directory.GetFiles(Path.Combine(android, "SDK", "build-tools"), "apksigner.jar", SearchOption.AllDirectories)
                .OrderByDescending(path => path, StringComparer.Ordinal)
                .First();
            Verify(Path.Combine(android, "OpenJDK", "bin", "java"), signer, summary.outputPath);
        }

        internal static void Verify(string java, string signer, string apk) {
            var start = new ProcessStartInfo(java, $"-jar \"{signer}\" verify --print-certs \"{apk}\"") {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            using var process = Process.Start(start);
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0 || !output.Contains("Signer #1 certificate SHA-256 digest: " + CERTIFICATE)) {
                throw new BuildFailedException("Unexpected SnowGlobe APK signer. Restore the original signing key before publishing. " + output);
            }
            UnityEngine.Debug.Log("Verified SnowGlobe APK signer " + CERTIFICATE);
        }
    }
}
