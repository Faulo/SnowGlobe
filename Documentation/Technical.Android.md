# Android prototype distribution

[Game design](index.md) · [Technical overview](Technical.md)

## Player flow

Install SnowGlobe once from an APK. In the main menu, tap **Check for updates** (*Nach Updates suchen*). If a newer build exists, the game downloads it, shows progress, and opens the Android installer. If the installed version is current, say so and stay in the menu.

The player should never have to visit Jenkins, locate a downloaded file, or uninstall the game. Plan for Android to ask for install confirmation. Keep normal startup independent of the update service.

## Proposed delivery path

Use a small static HTTPS site behind the existing reverse proxy. Keep Jenkins private. The phone needs read access to two kinds of file.

| Proposed path | Purpose | Cache policy |
| --- | --- | --- |
| `/snowglobe/main/latest.json` | Identifies the newest published APK | Revalidate on every check |
| `/snowglobe/main/<versionCode>/SnowGlobe.apk` | The same signed APK for first installs and updates | Immutable |

A public URL would allow anyone with the address to download the prototype. If access should be limited to testers, use a small service that exchanges an enrollment code for device access and issues short-lived download links. Never ship Jenkins credentials in the app.

## From a successful build to a release

1. **Build.** Jenkins runs the Android stage with `BUILD_FOR_ANDROID=1` and archives `build-android.apk`. Before distributing a first installation, replace the Unity template application ID, assign a strictly increasing Android version code, and sign with a stable project key. Keep a protected backup of the key outside Jenkins.
2. **Select.** A separate trusted publisher should take the artifact from a specific successful `main` build. Verify the package ID, signing certificate, and version code from the APK. Reject failed, unstable, stale, and incorrectly signed builds. Never publish based solely on the existence of an archive.
3. **Publish.** Upload the APK first. Confirm its size and SHA-256 digest at the destination. Then atomically replace the manifest, serializing publication so an older job cannot move the channel backwards. A failed upload leaves the previous version available.
4. **Recover.** If a prototype is broken, rebuild the last good revision with a higher version code. Keep a direct installation link available in case the in-game button itself breaks.

Use the installed Android version code for comparisons. A Git SHA identifies the source revision. A display version helps the player report which build they have. See [Android versioning](https://developer.android.com/studio/publish/versioning) and [app update identity](https://developer.android.com/google/play/app-updates).

### Manifest example

Illustrative values only. Resolve the relative APK path against the manifest URL and keep it under the same HTTPS origin and channel directory. The publisher should sign the manifest and the app should verify it with a bundled public key.

```json
{
    "schema": 1,
    "applicationId": "net.slothsoft.snowglobe",
    "versionCode": 42,
    "versionName": "0.1.0",
    "commit": "0123456789abcdef0123456789abcdef01234567",
    "apk": "42/SnowGlobe.apk",
    "bytes": 32000000,
    "sha256": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
}
```

## On the phone

- **Check.** Fetch the manifest only on request. Reject unknown schemas, unexpected identities, and untrusted download locations. Download only a higher version code.
- **Download.** Stream to temporary app storage. Allow cancellation. Check free space, byte count, digest, package ID, version, and signing identity before handing off to Android. Delete incomplete or rejected files.
- **Install.** Use a small native Android bridge to [PackageInstaller](https://developer.android.com/reference/android/content/pm/PackageInstaller). Declare `REQUEST_INSTALL_PACKAGES`. On API 26 and later, check [canRequestPackageInstalls](https://developer.android.com/reference/android/content/pm/PackageManager#canRequestPackageInstalls()) and offer to open settings if needed. The browser and the game are separate [installation sources](https://developer.android.com/distribute/marketing-tools/alternative-distribution). Check the target phone's supervision settings and [developer verification requirements](https://developer.android.com/developer-verification) with an adult.
- **Finish.** Save progress before replacement. Handle Android's confirmation request, cancellation, and failure. On next launch check the installed version and clear temporary state. A separate launcher and silent installation are outside the first prototype.

## Device test

Use three signed builds with visible version labels and one persistent test setting.

| Test | Pass condition |
| --- | --- |
| Install A, then check while A is current | No APK download. The menu remains usable |
| Publish B, then tap the button in A | Download starts, Android offers installation, and B retains the test setting |
| Publish C, then tap the button in B | The updated app can update itself again |
| Deny installation, cancel, lose connectivity, or run out of space | The current game stays usable and the player can retry |
| Serve a corrupt file, wrong signer, wrong package, or older version | No replacement. A valid newer build still works afterward |
| Fail a Jenkins build or interrupt publication | The manifest still points to the last complete successful release |
