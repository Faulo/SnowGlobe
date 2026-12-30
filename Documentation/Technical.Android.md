# Android prototype distribution

[Game design](index.md) · [Technical overview](Technical.md)

## First technical milestone

Install one APK without an app store. On launch, SnowGlobe checks our server for the latest successful prototype from `main`. From then on the player should receive new builds without finding a download, confirming another install, or reopening the game by hand.

**Proposed first approach** — test self-update in a minimal Android build before building a separate launcher. Android explicitly supports an app updating itself under certain conditions. Whether the target phone can complete the entire flow unattended remains unverified.

## What Android allows

- **Initial setup.** Android 8 and later authorize installation from each source separately. Permission for the browser that installs the first APK does not transfer to SnowGlobe. Include setup for SnowGlobe as an installer in the initial adult-led setup. Check the actual phone's OS, supervision settings, and relevant developer verification requirements. See [alternative distribution](https://developer.android.com/distribute/marketing-tools/alternative-distribution) and [Android developer verification](https://developer.android.com/developer-verification).
- **Subsequent installs.** Starting at API 31, an eligible self-updater can request `USER_ACTION_NOT_REQUIRED` on a `PackageInstaller` session. It needs authorization to request installs, the `REQUEST_INSTALL_PACKAGES` and `UPDATE_PACKAGES_WITHOUT_USER_ACTION` declarations, and an APK targeting a sufficiently recent API for that OS. Check the [target SDK table and installer conditions](https://developer.android.com/reference/android/content/pm/PackageInstaller.SessionParams#setRequireUserAction(int)) for each test device.
- **Limits.** Handle [STATUS_PENDING_USER_ACTION](https://developer.android.com/reference/android/content/pm/PackageInstaller#STATUS_PENDING_USER_ACTION) even when requesting unattended installation. A confirmation prompt after setup fails our hands-free test. The project's current minimum of API 25 includes devices without this API 31 option.
- **Identity.** Pick the application ID and protect the signing key before distributing the first prototype. Keep both stable and increase `versionCode` for each published build. See [Android app updates](https://developer.android.com/google/play/app-updates).

## Proposed path from Jenkins to the phone

1. Build a signed APK from a passing revision of `main`. Keep signing credentials outside the repository. Publish the immutable artifact before updating the channel manifest.
2. Serve a signed manifest over HTTPS with the application ID, version code, commit SHA, APK URL, byte length, and SHA-256 digest. Only advance the channel to a newer successful build.
3. At startup, verify the manifest using a trusted public key bundled with the app. Compare the installed version code with the published one. If the check times out or there is no newer build, continue with the installed version.
4. Download to temporary storage. Check size, digest, package identity, version, and signing identity before submitting an install session. Reject inconsistent files and keep the working installation available.
5. Save progress and the pending build identifier before committing the session. Verify the installed version after replacement and measure whether the player returns to the game automatically. Treat successful installation and successful return to play as separate results.

## Device test

Use three signed builds with visible version labels and one persistent test setting. Keep the phone's normal restrictions in place.

| Test | Pass condition |
| --- | --- |
| Install A | An adult installs the APK and completes one-time setup. Record every permission and prompt |
| Publish B, then launch A | B becomes playable without another tap. The test setting survives |
| Publish C, then launch B | C becomes playable the same way, proving the updater still works after replacing itself |
| Launch C again | No repeated download, prompt, or restart |
| Disconnect during a download, corrupt the file, or serve an older manifest | The existing build remains usable. A later valid release can still update it |

If replacement succeeds but return to play fails, test a small launcher that stays in the foreground while updating the game. It would need to install the game initially and qualify as its installer or update owner. Test launcher updates too. A launcher alone cannot guarantee silent installs. If device policy blocks both approaches, record that constraint before deciding which devices or provisioning model to support.
