# Android prototype distribution

[Game design](index.md) · [Technical overview](Technical.md)

## Player flow

Install SnowGlobe once from a public APK. Keep two actions separate in the main menu.

- **Check for updates** (*Nach Updates suchen*) finds and downloads a newer build of the installed branch. If that branch is missing or already current, stay in the menu.
- **Switch branch** (*Branch wechseln*) lets the player explicitly choose another branch, initially `main` or `develop`. Show the destination branch and build before downloading its latest compatible APK. Switching back must work even when the destination has a lower Jenkins build number.

The player should never have to visit Jenkins, locate a downloaded file, or uninstall the game. Plan for Android to ask for install confirmation. Keep normal startup independent of the update service.

## Proposed versioning for sideloaded prototypes

[Android allows an update with an equal version code](https://developer.android.com/google/play/app-updates) when the application ID and signing identity match. Use one stable SnowGlobe package ID and one protected project signing key across both branches. Keep Android `versionCode` at 1 for this prototype series. A higher code on either branch would prevent returning to an APK with a lower code.

Embed the branch name and Jenkins `BUILD_NUMBER` in the APK at build time, for example as Android manifest metadata. Read these values from the installed app on every launch. The installed APK determines which branch to follow, so a failed or cancelled switch leaves the current branch active.

Treat build numbers as ordered only within a branch. Keep each job's numbering increasing across job recreation. Revisit this scheme before store distribution. Equal version codes mean Android will also accept older correctly signed prototypes, so the app must reject stale builds during normal checks.

## Jenkins and website

1. Jenkins builds and signs the APK. After a successful build, copy it into the `daniel-schulz_farah-data` volume on `groke` at `/builds/SnowGlobe/<branch>/<commit-hash>.apk`. Write a temporary file and rename it when complete. Jenkins finishes here.
2. The website serves the public JSON array at `https://daniel-schulz.slothsoft.net/Games/SnowGlobe/Builds`. Add a numeric `buildNumber` extracted from the APK. Check that the embedded branch matches its directory. For a rebuild of the same commit, refresh cached metadata and the download together.
3. The app filters the index by requested branch and device compatibility, then selects the greatest `buildNumber` in that branch. Ignore entries missing the build number. Use `modifiedAt` for display and `commit` for diagnostics.

## On the phone

- **Check.** For a normal update, require a strictly higher build number on the installed branch. Only an explicit switch may choose another branch. Never fall back to another branch when no build is available.
- **Download.** Resolve `downloadUrl` against the website's HTTPS origin. Stream to temporary storage and allow cancellation. Check `sizeBytes` and `sha256`, then verify the APK signature, package ID, branch, and build number before handing off to Android. Delete incomplete or rejected files.
- **Install.** Use a small native Android bridge to [PackageInstaller](https://developer.android.com/reference/android/content/pm/PackageInstaller). Declare `REQUEST_INSTALL_PACKAGES`. On API 26 and later, check [canRequestPackageInstalls](https://developer.android.com/reference/android/content/pm/PackageManager#canRequestPackageInstalls()) and offer to open settings if needed. The browser and the game are separate [installation sources](https://developer.android.com/distribute/marketing-tools/alternative-distribution). Check the target phone's supervision settings and [developer verification requirements](https://developer.android.com/developer-verification) with an adult.
- **Finish.** Save progress before replacement. Handle confirmation, cancellation, and failure. On next launch show the installed branch and build. Test older builds against newer save data before sharing saves across branches. Use separate save slots if the formats diverge.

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

Repeat with a corrupt download, wrong signer, mismatched branch, and interrupted transfer. Each failure should leave the current game usable and allow a retry.
