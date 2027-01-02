# Technical overview

[Game design](index.md) · [UI workflow](Technical.UI.md) · [Android updates](Technical.Android.md) · [Terrain prototype](Technical.World.md)

## User interface

[Snow Globe in Figma](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=0-1) is the source of truth for UX and UI design. Follow the [UI workflow](Technical.UI.md) when designing a screen or building it in Unity.

## Proposed prototype sequence

| Order | Question | Evidence to collect |
| --- | --- | --- |
| 1. [Android distribution](Technical.Android.md) | Can one install follow a branch and switch in either direction? | Update on one branch, switch to another, and switch back on the target phone |
| 2. [Controller](Feature.Riding.md) | Can a beginner steer and slow down deliberately? | Repeatable runs on a small test slope in portrait |
| 3. [Earth streaming](Technical.World.md) | Can the same controller ride real geometry? | A continuous run across a tile boundary with visible tracks |
| 4. [Presentation](Feature.Presentation.md) | Can the player read board contact through sight and sound? | Compare turns and skids on the phone screen and speaker |

The controller needs a reliable test slope throughout development. Keep it available after streaming works so a change in map data cannot silently change the reference ride.

## Controller and surface data

For the first slope, try separating the controller into four parts.

- **Touch input** translates gestures into rider intent. Record the intent over time to compare controller revisions against the same input.
- **Surface queries** supply contact position, surface normal, and material. A hand-built slope and streamed terrain should answer the same queries.
- **Board simulation** resolves motion and reports contact, velocity along and across the board, edge angle, and load. Keep the rules in plain C# where practical.
- **Presentation** uses those results for rider pose, camera, tracks, and FMOD. A skid should look and sound like a skid on the same turn.

Start by measuring speed in metres per second, slope and edge angles in degrees, and the delay from touch to visible motion in milliseconds. Use a fixed test run to compare changes to grip, turn response, and braking. Choose performance targets after measuring on the target phone.

## Repository baseline

| Area | Starting point | Where to look |
| --- | --- | --- |
| Editor | Unity 6000.3.31f1 | `ProjectSettings/ProjectVersion.txt` |
| Rendering | Universal Render Pipeline, linear color space | `ProjectSettings/GraphicsSettings.asset`, `ProjectSettings/ProjectSettings.asset` |
| Input | Unity Input System with starter Player and UI maps | `Assets/InputSystem_Actions.inputactions` |
| Scene | MainMenu is the only enabled build scene. SampleScene remains available in the Editor | `Assets/Scenes/MainMenu.unity`, `Assets/MainMenu` |
| Android | Portrait, `net.slothsoft.snowglobe`, minimum API 25, version code 1. See [signing status](Technical.Android.md#signing) | `ProjectSettings/ProjectSettings.asset` |
| CI | Jenkins builds documentation, runs tests and formatting checks, and builds Android on all branches. Successful `develop` and `main` builds publish numbered APKs. Only `main` also builds WebGL and publishes the extracted site to `/data/builds/$PROJECT_NAME/main/html`. | `.jenkins/unityProject.develop.properties`, `.jenkins/unityProject.main.properties`, `.jenkins/Jenkinsfile.groovy` |

The [updater](Technical.Android.md) is the first prototype. FMOD, riding and map streaming are planned work.

## Verification

Use Edit Mode tests for motion rules and update selection. Use Play Mode tests for Unity interactions such as terrain contact and camera tracking. Check touch ergonomics, installation, frame times, memory, and audio on the actual device.
