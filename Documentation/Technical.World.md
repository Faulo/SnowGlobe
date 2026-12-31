# Streaming and snow prototype

[Snow-covered Earth](Feature.World.md) · [Art and sound](Feature.Presentation.md) · [Technical overview](Technical.md)

## In-game map

Open **Explore map** on the main menu. The initial view is centred on Oberwiesenthal at 355500 E, 5587125 N in ETRS89 / UTM 33N. Drag to pan. A pinch or mouse wheel zooms around the point under the fingers or cursor. The buttons zoom around the centre. The map stays north up.

The map uses the [production terrain service](https://snow-globe.slothsoft.net/Terrain). It waits briefly for movement to settle before loading newly visible tiles, starting near the centre with up to four visible tiles loading at a time. An uncached 2 km block can take a while to prepare. The client shares its metadata request across tiles and follows HTTP 202 retry intervals. Each 250 m square uses a 512 × 512 aerial photograph. The phone requests neither elevation nor building geometry for this test.

The app keeps block metadata and JPEGs in `Application.persistentDataPath/Map/v1`. Reopening a saved view requires no catalogue check or revalidation. The metadata pins each block to the revision first seen. Panning away releases textures from memory and leaves the files on disk. The cache currently has no size limit, automatic expiry or refresh. Clearing app data removes it. PlayerPrefs holds the last centre and zoom. Coordinates stay on the device apart from tile IDs sent to the server for missing data.

To check offline behaviour, wait for the loading label to disappear, close the app, enable airplane mode and reopen the map. **Saved map** means this session has downloaded no photos. Pan into an uncached area and check that saved squares remain visible. Reconnect and use **Retry** to fill missing squares. The download count covers the current visit to the map.

## Editor terrain sample

The first sample uses two adjacent 250 m tiles in Saxony. Start DDEV in `server-snow-globe.slothsoft.net` to run Farah and its GDAL worker. The [terrain explorer](https://snow-globe.ddev.site/) shows the available squares. The [Farah catalogue](https://snow-globe.ddev.site/Terrain) lists the revision, source files, coverage and layer formats for each block.

Open **Window → SnowGlobe → Terrain Preview** in the Unity Editor. Enter the southwest UTM 33N coordinates in metres and press **Load**. The second tile is immediately east of the first. Drag to orbit and scroll to zoom. Gold lines trace roofs and cyan lines trace walls. This tool runs only in the Editor and leaves the scene unchanged.

| Sample | East | North | What to check |
| --- | ---: | ---: | --- |
| Oberwiesenthal | 355250 | 5587000 | Streets, roof alignment and continuity across the seam |
| Fichtelberg | 354500 | 5588250 | Summit relief and wall bases on sloping terrain |

The server converts GeoSN DGM1 to signed decimetres at 1 m cell centres. The preview joins adjacent columns in one mesh and skips quads that touch a missing height. DOP20 orthophotos supply the colour, resampled to 512 × 512 pixels per tile. LoD2 buildings use the same local east, up and north axes. Some original walls reach down to sea level on the mountain. The importer flags buildings with adjusted walls and uses local ground heights where available.

The preview asks Farah for the first tile's block using `/Terrain?tile=355250_5587000`. When a block is missing, Farah queues a 2 km import. The preview waits according to the HTTP 202 response's `Retry-After` header, then pins all three layer downloads to the returned revision. Stopping the wait leaves the server job running. The worker downloads the corresponding GeoSN archives once per block.

Credit GeoSN under [dl-de/by-2-0](https://www.govdata.de/dl-de/by-2-0) and identify the modifications when distributing the adapted data. See [GeoSN usage terms](https://www.geodaten.sachsen.de/rechtsgrundlagen-und-nutzungsbedingungen-4509.html). Android streaming, snow, collisions and semantic features such as water polygons remain future work.

Use a manually selected coordinate first. For the optional current-location shortcut, propose a one-time foreground lookup. Avoid logging coordinates or retaining a location history. Review what location a tile request reveals to the provider before testing with a child.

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
