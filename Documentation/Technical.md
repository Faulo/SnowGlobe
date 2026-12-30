# Technical overview

[Game design and features](index.md) · [Feature template](Feature.Template.md)

## Current Unity project

| Area | Current configuration | Source in the repository |
| --- | --- | --- |
| Editor | Unity 6000.3.31f1 | `ProjectSettings/ProjectVersion.txt` |
| Rendering | Universal Render Pipeline, linear color space | `ProjectSettings/GraphicsSettings.asset`, `ProjectSettings/ProjectSettings.asset` |
| Input | Unity Input System with `Player` and `UI` action maps | `Assets/InputSystem_Actions.inputactions` |
| Scenes | `Assets/Scenes/SampleScene.unity` is the only enabled build scene | `ProjectSettings/EditorBuildSettings.asset` |
| CI | Jenkins builds the documentation and runs tests and formatting checks. | `.jenkins/unityProject.properties` |

The scene and action maps come from the starter project. Gameplay controls and scene layout are still open.

## Shared systems

Keep implementation notes on the feature page until multiple features share a system. Describe the shared behavior here and link back to the features that rely on it.

| System | State it owns | Inputs | Events it emits | Features that use it |
| --- | --- | --- | --- | --- |
| No shared systems defined yet | — | — | — | — |

## Questions for the first prototype

- Which platforms, devices, and input methods should the first prototype support?
- What state should survive a restart?
- Which interaction needs an early playtest, and how will we judge whether it works?

## Verification

Use deterministic Edit Mode tests for gameplay rules in plain C#. Use Play Mode tests for behavior that depends on the Unity runtime. Check the playable build against the acceptance checks on each feature page.
