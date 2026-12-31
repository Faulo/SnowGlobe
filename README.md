# SnowGlobe

Ride a snowboard through a snow-covered version of the real world. Pick a place on Earth, find a line, and look back at the tracks you left.

SnowGlobe is in early design for Android phones. The game uses portrait orientation, touch controls, and a third-person camera.

Open **Docs** for the game design and technical notes. In the repository, start with `Documentation/index.md`.

## Project layout

Keep SnowGlobe C# and code-related assets in the embedded [SnowGlobe package](Packages/net.slothsoft.snow-globe). Keep game content, scenes, and app configuration in `Assets` and `ProjectSettings`.

| Package folder | Namespace or purpose |
| --- | --- |
| `Runtime` | `Slothsoft.SnowGlobe` |
| `Runtime/Entities` | `Slothsoft.SnowGlobe.Entities` |
| `Runtime/Player` | `Slothsoft.SnowGlobe.Player` |
| `Models` | Assets that implement behavior alongside the code, such as animator controllers |
| `Tests/EditMode` | `Slothsoft.SnowGlobe.Tests.EditMode` |
| `Tests/PlayMode` | `Slothsoft.SnowGlobe.Tests.PlayMode` |
