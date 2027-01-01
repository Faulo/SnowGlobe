# Android prototype distribution

[Game design](index.md) · [Technical overview](Technical.md) · [Main menu in Figma](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=6-64)

## Player flow

Install a menu build once from a public APK. Use `develop` for ongoing work and `main` for milestone releases. The old Unity template builds through main #18 have a different application ID. They cannot update into SnowGlobe. Unity Localization selects the system locale with English as the fallback. When a download starts, Unity passes the localized notification channel, title, progress template and status messages to WorkManager. The worker keeps that language for the transfer even if the Unity process exits or the device language changes. Keep the progress placeholder `{0}` compatible with both Unity and Java MessageFormat. Startup checks local transfer state. Only an explicitly requested download can resume automatically.

- **Check for updates** (*Nach Updates suchen*) offers the newest build of the installed branch if its number is higher. If that branch is missing or already current, stay in the menu.
- **Switch branch** (*Branch wechseln*) lets the player explicitly choose another branch, initially `main` or `develop`. Show the destination branch and build before downloading its latest compatible APK. Switching back must work even when the destination has a lower Jenkins build number.

The player should never have to visit Jenkins, locate a downloaded file, or uninstall the game. Plan for Android to ask for install confirmation. Keep normal startup independent of the update service.

## Versioning for sideloaded prototypes

[Android allows an update with an equal version code](https://developer.android.com/google/play/app-updates) when the application ID and signing identity match. Use one stable SnowGlobe package ID and one protected project signing key across both branches. Keep Android `versionCode` at 1 for this prototype series. A higher code on either branch would prevent returning to an APK with a lower code.

The website takes the version from the APK filename. Before the Unity build, Jenkins stamps `net.slothsoft.snowglobe.build` in the embedded Android library manifest with `BRANCH_NAME/BUILD_NUMBER`. The installed manifest is the source of truth. No branch choice is saved on the device. A cancelled download or installation leaves the installed branch active. Unstamped builds use `main/0`, displayed as a local build.

Treat build numbers as ordered only within a branch. Keep each job's numbering increasing across job recreation. Revisit this scheme before store distribution. Equal version codes mean Android will also accept older correctly signed prototypes, so the app must reject stale builds during normal checks.

## Signing

Both branches use the Jenkins **Certificate** credential `Slothsoft-SnowGlobe-Android` scoped to `projects/SnowGlobe`. It holds a PKCS#12 keystore and password. The alias is `snowglobe`. The certificate expires on 2076-12-31. Its SHA-256 fingerprint is `b7ec050389651df1aeb7df38677168e9e3cef2cac4582fd62b76feea6dd922f7`.

Jenkins can use either Linux Unity agent. The shared Unity library archives `intermediate-android.apk` with the agent's debug signature. Only after a successful build does the pipeline bind the credential and use the Editor's Android SDK [apksigner](https://developer.android.com/tools/apksigner) to sign `build-android.apk`. Publication requires a valid signature and exactly one signer matching the fingerprint above. Keep an independent protected backup of the keystore and password. Restore the original key if verification fails. Keep secrets out of Git.

**One-time migration.** The public debug-signed menu builds (main #19 and #21, develop #1 and #2) cannot update to the new signer. Uninstall those builds once and install the latest public APK. This clears local app data. Fresh installs need no migration. Use the same key for all subsequent builds, including after an agent replacement.

## Jenkins and website

1. After a successful Android build, Jenkins retrieves the archived `build-android.apk` on Mörkö. It uses `rclone copyto --checksum --immutable` to publish the APK at `/builds/SnowGlobe/<branch>/<BUILD_NUMBER>.apk` in the `daniel-schulz_farah-data` volume on `groke`. An identical retry succeeds. Different content at the same path fails publication and leaves the existing file intact.
2. The [website index](https://daniel-schulz.slothsoft.net/Games/SnowGlobe/Builds) groups builds by branch. For example, `main/42.apk` appears in the `main` array with `"version": "42"`. The website also supplies `sizeBytes`, `modifiedAt`, and `downloadUrl`.
3. `BuildIndex` reads only the requested branch's array and selects the largest positive decimal `version`. This puts `100` after `99` regardless of order. It ignores legacy commit hashes and timestamps. The index currently returns absolute HTTP links. Validate the host and default port first, then rebuild the path and query on the fixed HTTPS origin. Both requests reject redirects.

## On the phone

- **Check.** For a normal update, require a strictly higher build number on the installed branch. Only an explicit switch may choose another branch. Never fall back to another branch when no build is available.
- **Permission.** The app declares `REQUEST_INSTALL_PACKAGES`. On API 26 and later, [canRequestPackageInstalls](https://developer.android.com/reference/android/content/pm/PackageManager#canRequestPackageInstalls()) determines whether to offer Android settings. The browser and the game are separate [installation sources](https://developer.android.com/distribute/marketing-tools/alternative-distribution). Check supervision settings and [developer verification requirements](https://developer.android.com/developer-verification) with an adult.
- **Download.** Confirm the destination and file size. On Android 13 and later, SnowGlobe asks once for notification permission. Declining leaves the menu usable. Switch apps or lock the phone while downloading. Reopen SnowGlobe or tap the notification to see progress or choose **Install**. **Cancel** discards the file.
- **Verify.** Only a foreground tap on **Install** starts verification. The Java bridge checks the byte count, package ID, version code, signer and exact branch/build on a worker thread. It removes the temporary file after staging or rejection.
- **Install.** Android's [PackageInstaller](https://developer.android.com/reference/android/content/pm/PackageInstaller) verifies the package and asks for confirmation. Android can close the game during replacement. Reopen SnowGlobe and check the installed build shown under the title.
- **Future saves.** Save progress before replacement. Test older builds against newer save data before sharing saves across branches. Use separate save slots if the formats diverge.

## Background transfers

Unity fetches the index. The embedded Android library schedules one connected [WorkManager](https://developer.android.com/develop/background-work/background-tasks/persistent) job for the selected APK. On API 31 and up, request expedited execution with a fallback to ordinary scheduling. Android may defer or interrupt work. Transient errors use WorkManager backoff with up to four retries. After a force stop, reopen the app to let Android reschedule work.

The menu looks up the saved work ID when enabled. It never schedules a second download on resume. The worker stores a partial file under that ID in private storage excluded from backups. A strong ETag permits a range request with `If-Range`. Append only on a matching 206 response with the expected range and ETag. A full 200 response replaces the partial file. Reject redirects. A changed installed build invalidates the pending offer.

## Device test

| Installed | Available | Action | Expected result |
| --- | --- | --- | --- |
| main #11 | main #12, develop #80 | Check | Install main #12 |
| main #12 | main #12, develop #80 | Check | Stay on main #12 |
| main #12 | develop #80 | Switch to develop | Install develop #80 |
| develop #80 | main #12, develop #81 | Check | Install develop #81 |
| develop #81 | main #12 | Switch to main | Install main #12 and follow main on the next check |
| develop #81 | main #12 | Cancel a switch to main | Keep develop #81 and follow develop |
| main #12 | develop #82 only | Check | Report main unavailable and keep main #12 |

Repeat with a corrupt download, wrong signer and mismatched branch. Each failure should leave the current game usable and allow a retry. Send the app to the background during download, reopen from the notification, interrupt the network, restart the process and cancel a partial download. Confirm **Install** appears only after completion and Android prompts only on request. Repeat without notification permission.

### Emulator setup

The published APK contains ARM64 libraries. On an x86 Windows host, use an Android Virtual Device with ARM64 translation. The Google APIs Android 16 x86_64 image (API 36 revision 7) worked with Windows Hypervisor Platform, four cores, a 720 × 1600 display at 320 dpi and 3 GB RAM. Verify that `adb shell getprop ro.product.cpu.abilist` includes `arm64-v8a`. The API 34 revision 12 translator crashed during menu startup on this host.

With the emulator and platform tools on PATH and a single test device connected, start the AVD and wait for Android to finish booting. Enable dynamic GLES and disable Vulkan on the emulator to exercise Unity's OpenGL ES fallback. Keep the project's device graphics settings unchanged.

```sh
emulator -avd SnowGlobe36 -no-snapshot -gpu host -feature GLESDynamicVersion,-Vulkan
```

In another terminal, install the starting APK and launch SnowGlobe. Perform subsequent updates from the menu to exercise the permission and installer flows.

```sh
adb install SnowGlobe.apk
adb shell am start -n net.slothsoft.snowglobe/com.unity3d.player.UnityPlayerGameActivity
```
