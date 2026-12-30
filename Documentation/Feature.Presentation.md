# Art and sound

[Game design](index.md) · [Riding](Feature.Riding.md) · [Terrain prototype](Technical.World.md)

## A consistent world from uneven imagery

Use *Valheim* as a visual reference. The source imagery may change resolution from one street to the next. Give it a common pixel scale, enlarge it with point filtering, and bring the colors into a shared palette with color grading.

For the first comparison, take two neighboring patches with very different source resolutions. View them together from the riding camera, first at rest and then at speed. Look for a visible seam, distracting shimmer, or lost detail that makes it hard to read the slope. Try a coarser grid before adding detail by hand.

Snow needs enough contrast to show changes in slope and fresh tracks. Test this in bright daylight and again in a shaded street. The line ahead should stay readable even where the source imagery is poor.

## What we need to make or source

| Asset | Starting point | First useful test |
| --- | --- | --- |
| Snowboard | A simple model made in Blender is feasible | The player can see which way the board points during a skid |
| Rider | A third-person avatar is essential. Model and animation sources are open | Use a temporary articulated figure to see whether lean and edge changes read on a phone |
| Environment | Build from streamed data and procedural snow. Hand-authoring a world of level assets is beyond the available art capacity | A recognizable slope remains readable at riding speed |

## The sound of snow

Use FMOD. *Lonely Mountains: Snow Riders* is the reference for detailed snow contact. There is no music. The sound of the board should tell the player something about each turn.

For the first mix, try driving the sound and the tracks with the same contact data.

| Contact | Sound | Candidate inputs |
| --- | --- | --- |
| Gliding | A continuous, soft rush | Speed along the surface |
| Carving | A focused cutting sound that builds as the edge loads | Edge angle and pressure |
| Skidding | A wider, rougher scrape | Sideways slip speed and surface type |
| Losing contact | The scrape falls away until the board touches down | Contact state and landing speed |

Test on the phone speaker. Can a listener distinguish a clean turn from a skid without looking at the screen? Sound sources and the final FMOD event layout are open.
