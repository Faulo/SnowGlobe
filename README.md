# SnowGlobe

Ride a snowboard through a snow-covered version of the real world. Pick a place on Earth, find a line, and look back at the tracks you left.

SnowGlobe is in early design for Android phones. The game uses portrait orientation, touch controls, and a third-person camera.

Open **Docs** for the game design and technical notes. In the repository, start with `Documentation/index.md`.

## Run the prototype

Open `Assets/Scenes/MainMenu.unity` in Unity 6000.3.31f1. The menu starts offline. Select **Check for updates** to query the [public APK index](https://daniel-schulz.slothsoft.net/Games/SnowGlobe/Builds). Local runs show `main / Local`. Installation is available on Android.

On a phone, start with a menu build of `net.slothsoft.snowglobe`. The old template APK is a separate application. The menu shows the installed branch and Jenkins number. Select the other branch to switch explicitly. See [Android distribution](Documentation/Technical.Android.md) for signing, installer permissions and verification.

## Project layout

Keep SnowGlobe C# and code-related assets in the embedded [SnowGlobe package](Packages/net.slothsoft.snow-globe). Keep game content, scenes, and app configuration in `Assets` and `ProjectSettings`.

| Package folder | Namespace or purpose |
| --- | --- |
| `Runtime` | `Slothsoft.SnowGlobe` |
| `Runtime/Menu` | UI Toolkit layout and menu controller |
| `Runtime/Updates` | Build selection and Android calls |
| `Runtime/Plugins/Android` | Native installer library and APK build identity |
| `Editor` | CI signing verification |
| `Runtime/Entities` | `Slothsoft.SnowGlobe.Entities` |
| `Runtime/Player` | `Slothsoft.SnowGlobe.Player` |
| `Models` | Assets that implement behavior alongside the code, such as animator controllers |
| `Tests/EditMode` | `Slothsoft.SnowGlobe.Tests.EditMode` |
| `Tests/PlayMode` | `Slothsoft.SnowGlobe.Tests.PlayMode` |
