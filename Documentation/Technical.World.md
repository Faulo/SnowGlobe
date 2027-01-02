# Streaming and snow prototype

[Snow-covered Earth](Feature.World.md) · [Art and sound](Feature.Presentation.md) · [Technical overview](Technical.md)

## In-game map

Open **Explore map** on the main menu. The initial view is centred on Oberwiesenthal at 355500 E, 5587125 N in ETRS89 / UTM 33N. Drag to pan. A pinch or mouse wheel zooms around the point under the fingers or cursor. The buttons zoom around the centre. The map stays north up.

The short edge spans 8 m to 8.5 km in portrait, with a 2.4 aspect ratio cap. The phone requests 512 × 512 JPEGs from the [production terrain service](https://snow-globe.slothsoft.net/Terrain?tile=352000_5584000&layer=photo&size=4000). The southwest tile ID and size in metres define the grid. At spans up to 240, 650, 1300, 2600, 5200 and 8500 m, the squares cover 100, 250, 500, 1000, 2000 and 4000 m respectively. The closest view magnifies the source pixels. The server combines the [GeoSN aerial service](https://geodienste.sachsen.de/wms_geosn_dop-rgb/guest?SERVICE=WMS&REQUEST=GetCapabilities) and the [Bavarian DOP20 service](https://geodatenonline.bayern.de/geodatenonline/seiten/wms_dop20cm) using their transparency masks. The phone waits for gestures to settle and loads up to four visible photos at a time, starting near the centre.

The server decides coverage. Panning, restoring a view and accepting GPS coordinates have no region bounds in the client. A location jump moves the map immediately and loads visible tiles through the normal cache. A 404 means the service has no imagery for that tile. A network error or upstream failure is retriable. A tile that straddles the edge of coverage can have blank portions.

During zoom the client keeps loaded tiles behind the new grid and draws both at the same map scale. When zooming out from a fully loaded view, the preview expands to the edge of the available photos until the requested view finishes loading. Reversing the gesture can reuse those textures. Panning drops offscreen previews. The scale bar and position marker track the displayed view.

The app keeps photos under `Application.persistentDataPath/Map/v1/photos` by grid size and coordinates. It also reads previously cached 250 m photos from the original block folders. New photos need no separate catalogue. Panning away releases textures and keeps files on disk. Neither cache has automatic expiry or a size limit. Clearing app data removes the phone cache.

At startup the menu requests Android foreground location permission. Approximate access enables network positioning. Precise access also enables GPS. Subscribe to available providers with a 10 second interval and read their last known fixes. Android controls actual delivery. Unity checks for new readings once per second across the menu, 2D map and 3D view. Stop listening on app pause or menu shutdown and resume on return.

**You are here** is disabled until a valid reading is available. The blue dot follows the latest reading. Tapping the button immediately centres the map there, preserving zoom and briefly showing the reported accuracy. Location updates alone leave the view unchanged and cause no map downloads.

The phone stores one reading in PlayerPrefs under `SnowGlobe.Location.v1` with latitude, longitude, accuracy and fix time. Newer valid readings replace it. The saved position has no expiry and stays usable after a restart, signal loss or permission denial. Clearing app data removes it. Map centre and zoom are saved separately. The phone sends missing tile IDs and grid sizes to SnowGlobe. On a server cache miss, the upstream imagery services see the corresponding bounding box. Both can reveal the area viewed. Review this before testing with a child.

To check offline behaviour, wait for the loading label to disappear, close the app, enable airplane mode and reopen the map. **Saved map** means this session has downloaded no photos. Pan into an uncached area and check that saved squares remain visible. Reconnect and use **Retry** to fill missing squares. The download count covers the current visit to the map.

The phone credits GeoSN under [dl-de/by-2-0](https://www.govdata.de/dl-de/by-2-0) and Bayerische Vermessungsverwaltung – [www.geodaten.bayern.de](https://www.geodaten.bayern.de) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The server crops, resamples, composites and encodes the photos as JPEGs. See [Bavarian usage terms](https://www.geodaten.bayern.de/odd/m/3/html/nutzungsbedingungen.html).

## Native terrain on Android

**3D** requests the area around the 2D map centre. Round the lookup point to 128 m in EPSG:25833, then ask Farah for [ground in Saxony](https://snow-globe.slothsoft.net/Terrain?layer=ground&tile=355456_5587072) or [ground in Bavaria](https://snow-globe.slothsoft.net/Terrain?layer=ground&tile=245248_5336960). The server chooses coverage and transforms only the lookup point into the provider's grid. The patch centre snaps to the nearest 256 m grid intersection. It can differ from the selected point. A window uses one native grid. Joining different projections remains open.

The server reads GeoSN DGM1 in EPSG:25833 and [Bavarian DGM1](https://geodaten.bayern.de/opengeodata/OpenDataDetail.html?pn=dgm1) in EPSG:25832. The SGH1 header gives the native EPSG code, southwest cell origin and bounds of 16 tiles. The first sample is half a metre east and north of the origin. The 513 × 513 little-endian Float32 heights in metres run west to east, then south to north. Preserve their original values and 1 m spacing through ingestion, transport and disk cache. Treat −9999 as missing. Omit empty tiles and cut holes in all quads touching missing samples.

Each of the four 256 m Unity Terrains shares a 257 × 257 height field with its TerrainCollider. Use local east, up and north axes and subtract the patch's whole-metre minimum from world Y. Each tile starts at its own minimum rounded down to a whole metre. Its vertical range is 32,766 steps. Start at 1/1024 m and double the step until the range covers the maximum with a metre to spare. This makes every coarser level representable on the finer grids. Only this Unity working copy loses precision.

Round absolute source heights to the nearest step before subtracting the tile base. Use the coarsest touching step at shared edges and all four owners at a corner. The extra ring of bounds around the four visible tiles gives the same answer when a neighbour loads separately. Connect both sides with `Terrain.SetNeighbors` for level of detail. It does not repair different heights. Run `GroundPatchTests` to check all 1,028 shared vertex pairs after Unity stores them.

HTTP 202 means preparation continues. Follow `Retry-After` until the window arrives or the player cancels. HTTP 404 on the central patch returns to the map. A separate `ground-image` request uses the same lookup key and supplies a 1024 × 1024 JPEG aligned to the outer sample centres. The app caches both files under `Map/v1/SGH1`. Snow is a plain shaded surface for inspecting relief.

## Camera and horizon

The suspended ball marks the selected point. Save the displayed centre before rounding the lookup key. Convert this point to the EPSG grid reported in SGH1, subtract the patch centre including the half-cell offset, then cast down against the loaded terrain. A missing surface returns to 2D. For a new drop, position the centre of the existing 1 m Rigidbody sphere 5 m above the hit. Raycast straight down from the spawn point and project gravity onto the collider's tangent plane to find the initial downhill heading. Use grid north on flat ground. Gravity and contact with the ground drive the ball.

Cinemachine Third Person Follow tracks a separate transform at the ball's interpolated position. Smoothly steer its yaw towards horizontal velocity above 0.5 m/s and keep the last direction at rest. Pitch follows the local slope and holds during jumps. The ball's spin never rotates the camera. Start 6.5 m behind the target and let obstacle avoidance pull the camera closer to clear terrain. Rotation Composer keeps the ball below centre. The 3D view takes no camera input.

Use a reversible 1.35 s zoom. Derive the top-down camera height from the visible map height and vertical field of view. Align with map north in the patch grid. Change camera distance exponentially, scaling the 2D layer around the centre by the same ratio. Fade the map into the terrain before tilting towards the Cinemachine shot. Sweep the arc for obstructions. Release physics once the camera arrives.

On **2D**, hold the body with its velocity and spin saved. Add local X and Z to the patch origin including the half-cell offset, then convert that native position back to EPSG:25833. Centre and save the map at its previous zoom. Request the return tiles during ascent. Keep the terrain resident with the brain and streaming paused in 2D. Selecting the same centre resumes the run, including after a centred zoom. Selecting a different point reuses the ball and starts from rest. Only the map position and zoom persist across menu visits.

The active window consists of three levels centred on one native patch. Each ring contains eight possible tiles around the preceding square. The full footprint is 4608 × 4608 m. Coverage stops at the provider boundary. The elevation label describes the central patch.

| Level | Tile width | Elevation spacing | Photo width |
| --- | ---: | ---: | ---: |
| Central Unity Terrain group | 512 m | 1 m | 1024 px |
| Middle ring | 512 m | 4 m | 512 px |
| Outer ring | 1536 m | 12 m | 512 px |

Every 250 ms, intersect the moving camera frustum with estimated tile bounds and prioritise tiles nearest the ball. Replace estimates with mesh bounds as data arrives. Always include tiles within 150 m, adding mesh colliders when they enter this range. Cancel other offscreen requests and retain completed tiles for the run. At most two geometry and two photo requests run concurrently.

Before each physics step, check for ground at the predicted position. Hold the ball at a gap and restore velocity and spin if the terrain arrives. At the edge of the fixed window or a permanent gap, return to 2D to start another run.

The server's `horizon` layer selects unmodified Float32 samples from the original grid for the SGL1 display meshes. The inner edge profiles use the finer spacing. Split each boundary triangle into a fan to meet those vertices, matching the central Terrain's stored Y values. Only neighbours within the camera's reach need mesh colliders. Fetch `horizon-image` when showing aerial imagery. Both layers share the central lookup key plus a size and signed tile offset. Cache by native footprint under `Map/v1/SGL1`. Reopen in airplane mode to check reuse. Starting elsewhere or closing the map releases the previous terrain, mesh and image resources.

## Legacy Editor terrain sample

The first sample uses two adjacent 250 m tiles in Saxony. Start DDEV in `server-snow-globe.slothsoft.net` to run Farah and its GDAL worker. The [terrain explorer](https://snow-globe.ddev.site/) shows the available squares. The [Farah catalogue](https://snow-globe.ddev.site/Terrain) lists the revision, source files, coverage and layer formats for each block.

Open **Window → SnowGlobe → Terrain Preview** in the Unity Editor. Enter the southwest UTM 33N coordinates in metres and press **Load**. The second tile is immediately east of the first. Drag to orbit and scroll to zoom. Gold lines trace roofs and cyan lines trace walls. This tool runs only in the Editor and leaves the scene unchanged.

| Sample | East | North | What to check |
| --- | ---: | ---: | --- |
| Oberwiesenthal | 355250 | 5587000 | Streets, roof alignment and continuity across the seam |
| Fichtelberg | 354500 | 5588250 | Summit relief and wall bases on sloping terrain |

The server converts GeoSN DGM1 to signed decimetres at 1 m cell centres. The preview joins adjacent columns in one mesh and skips quads that touch a missing height. DOP20 orthophotos supply the colour, resampled to 512 × 512 pixels per tile. LoD2 buildings use the same local east, up and north axes. Some original walls reach down to sea level on the mountain. The importer flags buildings with adjusted walls and uses local ground heights where available.

The preview asks Farah for the first tile's block using `/Terrain?tile=355250_5587000`. When a block is missing, Farah queues a 2 km import. The preview waits according to the HTTP 202 response's `Retry-After` header, then pins all three layer downloads to the returned revision. Stopping the wait leaves the server job running. The worker downloads the corresponding GeoSN archives once per block.

Credit GeoSN under [dl-de/by-2-0](https://www.govdata.de/dl-de/by-2-0) and identify the modifications when distributing the adapted data. See [GeoSN usage terms](https://www.geodaten.sachsen.de/rechtsgrundlagen-und-nutzungsbedingungen-4509.html). Keep the preview's decimetre export separate from the Android terrain path.

## From map to ride

1. Convert geographic coordinates to a shared local frame in metres near the starting point. Check height references and shared tile edges before generating collisions.
2. Build the snow surface from elevation and obstacles. Smooth small discontinuities while preserving meaningful slopes. Derive the visible surface and rideable collision from the same heights.
3. Resample imagery onto a common grid in world space before point filtering. Align the grid across tile edges. Keep the original data available for classification before color grading.
4. Fetch ahead along the direction of travel. Keep collision under the rider until replacement terrain is ready. Test a slow connection and a turn back toward a recently unloaded tile.
5. Write board contact into a per-tile track mask. Start with visual marks only. Vary width with slip and carry a stroke across borders. Measure memory before deciding how far back tracks should persist.

## Enrichment experiments

| Question | First experiment | What could go wrong? |
| --- | --- | --- |
| Can imagery suggest a physics material? | Compare color samples with known ground types and available map tags. Use a consistent snow material where uncertain | Shadows, seasonal imagery, and provider changes can alter grip halfway through a turn |
| Can we identify water? | Compare mapped shorelines with imagery and elevation | Missing or stale polygons could put the starting point in an unexpected place |
| Can we light the world at local time? | Use the selected coordinates and current time for the sky. Test procedural window lights where building data exists | A building footprint alone gives no reliable window positions or occupancy. Night can hide the route |

## Test route

Ride across a seam, skid, turn around, and cross the same seam again. Check for a collision bump, a gap in the trail, a jump in pixel scale, or a change in grip with no visible cause. Repeat with the next tile delayed. Record frame time, peak memory, bytes fetched, and how far ahead the player could see usable terrain.
