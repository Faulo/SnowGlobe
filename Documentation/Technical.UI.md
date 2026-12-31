# UI design and Unity handoff

[Technical overview](Technical.md) · [Snow Globe in Figma](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=0-1) · [Android update flow](Technical.Android.md)

**Figma is authoritative for UX and UI design.** Make changes to screen flow, layout, appearance and interaction states in the shared file first. If Unity differs from the design, bring the implementation back into agreement with Figma.

## Design in Figma

- Design exclusively for Android phones in portrait. Use a **1080 × 1920** reference frame and scale the UI for other portrait screen sizes.
- Bind colors, font family, style and size, dimensions, spacing and corner radii to Figma variables. Use auto layout for sizes that depend on the content or available space.
- Keep one top-level frame per distinct screen. Add another frame only when the layout changes enough to need a separate design.
- Use component variants for states and alternate forms. Wire interactions between variants with **Change to** and use **Play** to review the flow. Keep a transition on the smallest component that owns everything it changes.
- Treat every string as example text. Use realistic values to check line wrapping, including longer German labels.

## Build in Unity

1. Import the Figma variables as-is. Preserve each name exactly, along with its type, value and any alias relationships. Keep screen scaling separate from the imported values.
2. Convert the screen's content nodes to UI Toolkit UXML. Preserve the hierarchy and names needed for binding. Map component states to UI Toolkit classes, pseudo-classes or visibility changes. Apply the imported variables through the UI styles.
3. Bind every text node to localization or game state. Localize prompts and button labels. Supply branch names, build numbers, sizes and progress from game state. Combine the two with localized format strings where needed.
4. Compare the result against the Figma prototype at the reference size and on other portrait aspect ratios. Check wrapping, touch targets, pressed states and which controls remain visible during each transition.

## Main menu

Build one UXML tree from the [main menu](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=6-64). Keep pressed feedback on the [button components](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=6-289). Put branch selection on [Update controls](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=6-49) so the selection and action label change together.

In Play, check that selecting the other branch changes **Check for updates** to **Switch branch** while the installed build stays visible. Exercise the offer, download and cancellation paths with example data. Unity owns network requests, download progress and Android installation. Prototype delays only simulate those operations.

| Figma element | Unity binding |
| --- | --- |
| Main Menu | `landscape` uses `Assets/MainMenu/Alpenglow.png` with a centered cover crop |
| `heading` | `title` shows the game name. `installed` shows the installed branch and build or a localized local-build label |
| `controls` | `status` describes the current step. The layout determines whether `branches`, `action` and `cancel` are visible |
| `branches` | `main` and `develop` use the selected state for the target branch. Choosing a target leaves the installed build unchanged |

The existing prototype lives in `Packages/net.slothsoft.snow-globe/Runtime/Menu`. Its panel in `Assets/MainMenu/MainMenu.asset` still uses a 390 × 760 reference and its USS contains literal values. The Figma baseline scales that layout to 1080 × 1920. Account for the panel scale once when adopting the new values to avoid scaling them twice.

## Tooling to develop

Flag recurring work here whenever Figma MCP alone cannot perform it reliably.

- **Variable synchronization.** Export the complete collection and import it into Unity repeatably. Report renamed or missing variables and unresolved aliases before overwriting an existing binding.
- **Content conversion.** Generate and update UXML from the chosen content tree. Preserve localization and game-state bindings on subsequent runs and flag unsupported component properties.
