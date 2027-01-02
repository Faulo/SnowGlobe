# UI design and Unity handoff

[Technical overview](Technical.md) · [Snow Globe in Figma](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=0-1) · [Android update flow](Technical.Android.md)

**Figma is authoritative for UX and UI design.** Make changes to screen flow, layout, appearance and interaction states in the shared file first. If Unity differs from the design, bring the implementation back into agreement with Figma.

## Design in Figma

- Design exclusively for Android phones in portrait. Use a **1080 × 1920** reference frame and scale the UI for other portrait screen sizes.
- Apply a semantic Text Style to every text layer. Bind colors, type sizes, spacing, dimensions and corner radii to Figma variables. Use auto layout for sizes that depend on the content or available space.
- Keep one top-level frame per distinct screen. Add another frame only when the layout changes enough to need a separate design.
- Use component variants for states and alternate forms. Wire interactions between variants with **Change to** and use **Play** to review the flow. Keep a transition on the smallest component that owns everything it changes.
- Treat every string as example text. Use realistic values to check line wrapping, including longer German labels.

### Variables

Use two local collections. Bind layers, components and Text Styles only to **Semantic** variables. Each semantic variable aliases one **Primitives** variable of the same type.

- **Primitives** holds literal values. Keep all 19 colors from [Snowfall by 🍄dots🍄](https://lospec.com/palette-list/snowfall) in `Snowfall`, numbered in palette order, including unused swatches. Group numeric values in `Length` by increasing size. An underscore marks the decimal point, so `Length/13_85` means 13.85 reference pixels.
- **Semantic** groups variables by purpose under `Color`, `Size`, `Typography`, `Spacing`, `Radius`, `Stroke` and `Shadow`. Group colors by role within `Color`. Keep separate roles even when they share a primitive.

For example, the primary button uses `Color/Action/fill`, which aliases `Snowfall/13-peach`. Its pressed variant uses `Color/Pressed/fill`, which aliases `Snowfall/12-tangerine`. To recolor just the primary action, change its semantic alias. Leave the palette intact.

### Typography

Choose a Text Style by the layer's role. Apply it in the source component so instances inherit it. To change the typeface for a role, open **Local styles → Text styles**, edit the style and choose an available family and face in the font picker. For example, edit `Title` to try a new logo font without changing the buttons.

| Text Style | Main menu use | Size variable |
| --- | --- | --- |
| `Title` | Game name (`title`) | `Typography/font-title-size` |
| `Subtitle` | Installed branch and build (`installed`) | `Typography/font-installed-size` |
| `Body` | Prompts and update messages (`status`) | `Typography/font-status-size` |
| `Button` | Language and branch choices, Explore map and Cancel | `Typography/font-button-size` |
| `Button/Primary` | Primary action at each update step | `Typography/font-action-size` |

Each style owns its family, weight and italic setting. Bind size inside the style and use `Typography/heading-tracking` for letter spacing in `Title` and `Subtitle`. Keep color and shadow bindings on the layers so selected and pressed states can share the same typography. After changing a face, check the German labels, build numbers and progress text at phone size.

## Build in Unity

1. Import both collections. Preserve each variable's full Figma path, type, value and alias target. Use its Web code syntax for USS references, such as `var(--color-action)` for `Color/Action/fill`. Keep screen scaling separate from the imported values.
2. Import Text Styles by their full names, including `Button/Primary`. Map each role to a reusable USS class and resolve its face to a Unity font asset. Preserve size and spacing references to the imported variables. Report missing faces or glyphs. The styles replace the former `font-family`, `font-style` and `font-title-style` strings.
3. Convert the screen's content nodes to UI Toolkit UXML. Preserve the hierarchy and names needed for binding. Map component states to UI Toolkit classes, pseudo-classes or visibility changes. Apply the imported variables and typography classes to the corresponding elements.
4. Bind every text node to localization or game state. Localize prompts and button labels. Supply branch names, build numbers, sizes and progress from game state. Combine the two with localized format strings where needed.
5. Compare the result against the Figma prototype at the reference size and on other portrait aspect ratios. Check wrapping, touch targets, pressed states and which controls remain visible during each transition.

## Localization

The **SnowGlobe** String Table Collection under `Assets/Localization` owns the English and German copy, including Android notification text. Edit it in **Window → Asset Management → Localization Tables**. Keep the shared keys stable. The project locale is English. Startup tries Unity's command-line override, the saved locale, the system locale and finally English. The local Addressables groups build with the player so startup works offline. Unity Localization initializes synchronously and preloads the selected table so the menu has labels on its first frame.

Unity's `PlayerPrefLocaleSelector` records the active language, including the first automatic selection. The menu switches `LocalizationSettings.SelectedLocale` and saves PlayerPrefs on tap. Keep **English** and **Deutsch** in their own languages in every table. The choice leaves the branch, update offer and download intact. An Android notification for an ongoing download keeps the language it started with.

Use UI Toolkit's `LocalizedString` binding on the UXML text property for static labels. For state-dependent messages call `Localize` with the table key and arguments. Branch IDs come from the game. Keep punctuation, units, number formats and placeholders in the tables. The `map.tiles` Smart String selects the plural form. Preserve the attribution links in `ground.credit`, `credits.type` and `credits.snowfall`.

To check a translation, switch the active locale in Play Mode while an update offer or map is visible. Verify the same build and selection remain visible, the decimal separator changes, and longer labels fit. Run `LocalizationTests` to check key coverage, format arguments, plurals and download sizes.

## Credits

The [Credits screen](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=51-120) opens from the [navigation row](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=51-135) beside Explore map. Show both buttons whenever the branch selector is available. The list scrolls on short screens. Keep **Menu** outside the scrolling content so it always returns to the previous branch selection.

Credit GeoSN and Bayerische Vermessungsverwaltung for adapted terrain and imagery. Link the provider and licence notices. Credit [Yoster Island](https://www.zone38.net/font/) to codeman38 and [Pixelify Sans](https://github.com/eifetx/Pixelify-Sans) to Stefie Justprince and the Pixelify Sans Project Authors. Keep both font notices under `Assets/StreamingAssets/ThirdPartyNotices`. The strip in `Assets/MainMenu/Snowfall.png` shows all 19 [Snowfall](https://lospec.com/palette-list/snowfall) colours by 🍄dots🍄 in palette order. Use the name dots in the game to fit the font's character set.

## Map

During the 3D run, `ride-input` captures the first pointer over the terrain. The map controls are above this layer. Buttons keep their own input and the camera follows automatically. End capture on release, cancellation, focus loss or return to 2D. Keep map navigation and transitions independent of the [ball controls](Feature.Riding.md#ball-controls).

Tune **Ball Controller** on **Ball Template** in MainMenu. `RideGesture` measures height fractions and event timestamps. A snap needs 4.5% upward travel at 0.65 view heights per second or faster. Strength reaches its maximum at 2.8 heights per second. The initial jump threshold is 50% crouch. Only one snap per contact reaches the physics step, including when a lift arrives in the same frame.

Both pointer axes use view height so a 45° flick has equal horizontal and vertical travel in portrait. Clamp lateral travel to the upward distance. A full leap adds 4 m/s along the surface in the chosen direction and 1.8 m/s along its normal. The spin axis is perpendicular to the normal and the boost. Dividing the tangential boost by the ball radius gives up to 8 rad/s. A crouched jump uses only the vertical gesture and targets up to 6 m/s upward.

The grip coefficient decreases from 0.12 to 0.01 during a slide. The mesh squashes to 55% height in a full crouch and stretches toward 145% on a full jump, easing back to round as upward speed falls. Both X and Z scale by the inverse square root of the height factor to preserve volume. The 1 m sphere collider stays round.

The [statistics panel](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=51-165) sits below the surface or location switch. Refresh it twice per second. Show latitude then longitude in decimal degrees for the displayed centre or moving ball. Add the ball centre's elevation in metres during a run. Show the magnitude of Rigidbody velocity in km/h and the average frames per second over the sampling interval.

Count bytes reported by active and completed UnityWebRequests for all map layers, including partial responses, retries and cancellations. Divide the change in bytes by elapsed unscaled time and 1,000,000 for MB/s. Retain the cumulative decimal MB total until the app exits. Exclude file cache reads and updater traffic.

Use the [Terrain view switch](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=46-97) at the right of the map bar. **3D** opens the terrain and **2D** starts the return flight or cancels an outstanding load. Tapping the switch during a flight reverses it. Show the elevation range in place of tile status. The [surface switch](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=46-106) replaces the location button once imagery is ready. It names the next surface. The panel expands beyond the 390 × 760 reference on wide displays to keep the controls apart.

The [ball target](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=47-109) shows a 32-point top view of the suspended sphere at the centre of the 2D viewport. Render it once on entry and again on suspension. The GPS dot draws above it. Both ignore pointer events. Hide the zoom controls during loading, flight and the run. Crossfade between tiles and the 3D scene during a reversible zoom. On return, keep the map scale and centre it on the frozen ball. A new centre selects a fresh drop.

The [current location button](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=48-119) sits above the scale and statistics, opposite **+** and **−**. Keep the **You are here** (**Mein Standort**) label in both states. Dim and disable the button until the first fix. A saved fix makes the button immediately available on restart. The blue dot with a white outline follows the latest fix and ignores pointer events. Tapping recentres the map and briefly shows accuracy above the button. Keep tile status and the 3D switch independent of location availability.

## Main menu

[Play the main menu](https://www.figma.com/proto/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?page-id=0-1&node-id=15-443&starting-point-node-id=15%3A443&scaling=scale-down) from the single [Android frame](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=15-443). Hold a button to check its pressed state. The [button components](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=6-289) own that feedback. [Update controls](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=6-49) changes the selection, prompt and available actions together. The installed build stays `main / Local` throughout the demo.

| Try in Play | Expected result |
| --- | --- |
| Tap **Deutsch**, then **English** | The selector highlight moves independently of the update controls. Figma uses sample copy. Unity translates the menu and remembers the selection |
| Hold **Explore map** beside **Credits** | The button turns orange until release. Map navigation is outside this menu prototype |
| Tap **Credits**, then **Menu** | The source and licence list opens and the main menu returns |
| Tap **Check for updates** on `main` | Checking gives way to **You're up to date.** and then the original prompt |
| Select `develop`, then `main` | The highlight moves and **Switch branch** changes back to **Check for updates** |
| Select `develop` and tap **Switch branch** | After checking, **Open settings** simulates granting install permission and reveals the offer for `develop #24` (56.0 MB) |
| Tap **Download**, wait for **Install**, then tap it | The sample shows 62% progress, waits for a tap to verify the APK, shows **Confirm in Android.** and returns to the start |
| Tap **Cancel** at each available step | Checking, permission and offer keep the selected target. Cancelling during download or at **Install** restores the installed branch |

Unity handles the real network, progress and Android operations. Keep the prototype delays in Figma. To review failure copy or German wrapping, inspect the **Retry** and **Deutsch** variants in the editor. For the full German example, pair **Deutsch** with the menu's `Installed` value `main  /  Lokal`.

Build one UXML tree from the [Main Menu instance](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=6-64). Map the primary button layers `action`, `switch-branch`, `open-settings`, `download`, `install` and `action-de` to the same Unity `action` control. Distinct layer names prevent Figma from carrying a pressed button's label into another step.

| Figma element | Unity binding |
| --- | --- |
| Main Menu | `landscape` uses `Assets/MainMenu/Alpenglow.png` with a centered cover crop |
| `heading` | `title` shows the game name. `installed` shows the installed branch and build or a localized local-build label |
| [`languages`](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=43-73) | `en` and `de` share the branch choice styling. Highlight the active locale and keep both choices available throughout the update flow |
| [`explore`](https://www.figma.com/design/qteQH4FxXBLXa9cUcqVHsx/Snow-Globe?node-id=15-4786) | Show **Explore map** (*Karte öffnen*) and **Credits** (*Quellen*) whenever `branches` is visible. Use `Spacing/explore-gap` above the status. In Unity, tapping this button opens the map |
| `controls` | `status` describes the current step. The layout determines whether `branches`, `action` and `cancel` are visible |
| `branches` | `main` and `develop` use the selected state for the target branch. Choosing a target leaves the installed build unchanged |

The existing prototype lives in `Packages/net.slothsoft.snow-globe/Runtime/Menu`. Its panel in `Assets/MainMenu/MainMenu.asset` still uses a 390 × 760 reference and its USS contains literal values. The Figma baseline scales that layout to 1080 × 1920. Account for the panel scale once when adopting the new values to avoid scaling them twice.

## Tooling to develop

Flag recurring work here whenever Figma MCP alone cannot perform it reliably.

- **Variable and Text Style synchronization.** Export both collections and local Text Styles together. Report renamed or missing variables, unresolved aliases and unmapped font faces before overwriting an existing Unity binding.
- **Content conversion.** Generate and update UXML from the chosen content tree. Preserve localization and game-state bindings on subsequent runs and flag unsupported component properties.
