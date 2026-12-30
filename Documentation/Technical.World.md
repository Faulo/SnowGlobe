# Streaming and snow prototype

[Snow-covered Earth](Feature.World.md) · [Art and sound](Feature.Presentation.md) · [Technical overview](Technical.md)

## First data sample

Start with two adjacent tiles on a familiar slope. Evaluate open Earth datasets for elevation, imagery, building geometry, and semantic features such as water polygons. Record coverage, resolution, tile size, attribution, and permission to cache, transform, stream, and redistribute each layer. The map display and the riding surface can use different sources.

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
