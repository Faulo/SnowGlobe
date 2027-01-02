# SnowGlobe

Ride a snowboard through a snow-covered version of the real world. Pick a place on Earth, find a line, and look back at the tracks you left.

SnowGlobe is in early design for Android phones. The game uses portrait orientation, touch controls, and a third-person camera.

Open **Docs** for the game design and technical notes. In the repository, start with `Documentation/index.md`.

## Run the prototype

Develop on `develop`. Reserve `main` for milestone releases. Switch to `develop` on your phone to receive ongoing updates.

Open `Assets/Scenes/MainMenu.unity` in Unity 6000.3.31f1. The menu starts offline. Select **Check for updates** to query the [public APK index](https://daniel-schulz.slothsoft.net/Games/SnowGlobe/Builds). Local runs show `main / Local`. Installation is available on Android.

Select **Explore map** (**Karte öffnen**) for a north-up aerial view of Oberwiesenthal in Saxony. Drag with one finger to pan and tap **+** or **−** to zoom from an 8 m view to an 8.5 km overview. Pinch zoom and the Editor mouse wheel also work. Tap **Menu** to go back.

The lower panel shows latitude and longitude in degrees, ball speed in km/h, FPS, current map download rate and total MB received since app launch. In 2D the coordinates follow the map centre. In 3D they follow the ball and include its elevation in metres. Cached files and app updates add nothing to the total.

Open **Credits** (**Quellen**) beside **Explore map** for the map providers, font authors and Snowfall palette. Tap **Menu** to return.

On Android the app asks for location access at startup. With permission it requests updates about every 10 seconds while in the foreground. **You are here** (**Mein Standort**) becomes available after the first fix. Tap it to jump immediately to the blue dot at the current zoom. The app keeps the latest position across restarts without expiry, so it can be out of date if GPS is off. New fixes move the dot and leave your chosen view alone.

Pan the map until the striped ball is over a slope and tap **3D**. The camera zooms down to the ball, which drops from five metres above that spot. The camera starts facing downhill, then follows automatically. Switch between **Snow** and **Aerial** to compare surfaces.

In **3D**, hold one finger on the terrain to slide. Pull down to crouch and reduce friction. Flick up from neutral for a short forward leap, or flick diagonally up-left or up-right to aim it. Faster flicks give stronger leaps and more spin. Pull down at least 9% of the screen height before flicking up for a vertical jump. The ball stretches as it rises. Release to roll again. The left mouse button works in the Editor.

Tap **2D** to freeze the ball and zoom out to its current position at your previous map scale. Tap **3D** to resume with the same speed and spin, or move the map centre to choose a new drop. You can reverse the transition by tapping the switch again. Returning to **Menu** ends the run.

Terrain and photos are cached for offline use. The ball waits if the next piece of ground is missing. At the edge of coverage or the 4.6 km square around the start, return to **2D** to pick a new spot.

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
