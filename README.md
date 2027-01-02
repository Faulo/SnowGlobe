# SnowGlobe

Ride a snowboard through a snow-covered version of the real world. Pick a place on Earth, find a line, and look back at the tracks you left.

SnowGlobe is in early design for Android phones. The game uses portrait orientation, touch controls, and a third-person camera.

Open **Docs** for the game design and technical notes. In the repository, start with `Documentation/index.md`.

## Run the prototype

Develop on `develop`. Reserve `main` for milestone releases. Switch to `develop` on your phone to receive ongoing updates.

Open `Assets/Scenes/MainMenu.unity` in Unity 6000.3.31f1. The menu starts offline. Select **Check for updates** to query the [public APK index](https://daniel-schulz.slothsoft.net/Games/SnowGlobe/Builds). Local runs show `main / Local`. Installation is available on Android.

Select **Explore map** (**Karte öffnen**) for a north-up aerial view of Oberwiesenthal in Saxony. Drag with one finger to pan and tap **+** or **−** to zoom from an 8 m view to an 8.5 km overview. Pinch zoom and the Editor mouse wheel also work. Tap **Menu** to go back.

On Android the app asks for location access at startup. With permission it requests updates about every 10 seconds while in the foreground. **You are here** (**Mein Standort**) becomes available after the first fix. Tap it to jump immediately to the blue dot at the current zoom. The app keeps the latest position across restarts without expiry, so it can be out of date if GPS is off. New fixes move the dot and leave your chosen view alone.

Centre the targeting ring on the point you want to inspect and tap **3D**. The camera orbits two metres above that point. Drag to rotate and tilt from straight down to straight up. Pinch or use **+** and **−** to zoom. If a slope gets in the way the camera moves closer. Looking toward the horizon loads more distant terrain as needed, up to a 4.6 km square. Switch between **Snow** and **Aerial** to compare the relief with the imagery. **2D** cancels loading and returns to the map. Downloaded terrain and photos work offline.

The server supplies aerial imagery for Saxony and Bavaria. It determines coverage for each tile. While zooming, the map scales existing photos until the new ones are available. The map restores the last view and reuses photos stored on the device. New areas and previously unseen detail levels need a connection. See [map streaming and storage](Documentation/Technical.World.md).

On a phone, install the latest public APK of `net.slothsoft.snowglobe`. If you installed a debug-signed prototype (main #19–21 or develop #1–2), uninstall it once before installing the studio-signed build. Uninstalling clears local app data. The menu shows the installed branch and Jenkins number. Select the other branch to switch explicitly. See [Android distribution](Documentation/Technical.Android.md) for signing, installer permissions and verification.

## Translations

Tap **English** or **Deutsch** below the build number to switch languages immediately. SnowGlobe remembers the language on this device. On first launch it uses the phone's language if supported and falls back to English.

Both languages ship in the app. Open **Window → Asset Management → Localization Tables** and select **SnowGlobe** to edit the strings. See [localization and UI bindings](Documentation/Technical.UI.md#localization).

## Project layout

Keep SnowGlobe C# and code-related assets in the embedded [SnowGlobe package](Packages/net.slothsoft.snow-globe). Keep game content, scenes, and app configuration in `Assets` and `ProjectSettings`.

| Package folder | Namespace or purpose |
| --- | --- |
| `Runtime` | `Slothsoft.SnowGlobe` |
| `Runtime/Menu` | UI Toolkit layout and menu controller |
| `Runtime/Map` | Map gestures, visible tiles and persistent photo cache |
| `Runtime/Updates` | Build selection and Android calls |
| `Runtime/Plugins/Android` | Background APK downloads, notifications, installer and build identity |
| `Runtime/Entities` | `Slothsoft.SnowGlobe.Entities` |
| `Runtime/Player` | `Slothsoft.SnowGlobe.Player` |
| `Models` | Assets that implement behavior alongside the code, such as animator controllers |
| `Tests/EditMode` | `Slothsoft.SnowGlobe.Tests.EditMode` |
| `Tests/PlayMode` | `Slothsoft.SnowGlobe.Tests.PlayMode` |
