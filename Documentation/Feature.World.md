# Snow-covered Earth

[Game design](index.md) · [Riding](Feature.Riding.md) · [Terrain prototype](Technical.World.md)

## The map is the level selector

Use a familiar, Google Maps-like view of Earth. A player can pick a place they know, explore somewhere far away, or choose to start near their current location. They can return to the map and go elsewhere at any time. The map interaction is the reference. The data provider is still open.

Location is optional. Ask at startup and keep the latest known position ready while the player explores. Enable the shortcut as soon as a position is available. Only a tap recentres the map. Keep manual selection available if the player declines or the phone cannot get a fix.

## What makes a place rideable?

Keep enough of the real place for the player to recognize it. Cover the surface in a heavy layer of snow and let the board leave marks. The trail is both a souvenir of the route and feedback on how the player rode it.

A real starting point might be a flat street, a roof, or the middle of a lake. Snow can soften a curb, but it cannot give a flat town a downhill run. How much should we change to make a place fun?

| Place to try | Design question | Experiment |
| --- | --- | --- |
| Familiar hill | Can the player recognize the place and spot a line from the start? | Compare the raw surface with a snow layer that smooths small obstacles |
| Flat neighborhood | How do we keep the freedom to start anywhere? | Offer a nearby downhill start alongside the exact pin. Try a way to push off on flat ground |
| Dense street | Can the player see a way through and keep the camera clear? | Ride the same corner at different speeds and watch for hidden obstacles |
| Shoreline | What happens when we cannot tell water from land? | Compare known water boundaries with the default snow surface before deciding how water behaves |

## A world that responds

Tracks are the first priority. Compare a narrow carved line with a broad, displaced patch of snow after a skid. How long should marks remain when the player rides away or revisits a place?

Further ideas depend on the data. A surface estimate could change grip and sound. A sky matched to the time at the chosen location could make the same run feel different at dusk. Lit windows could make a town legible after dark. Water detection, light sources, and the balance between darkness and visibility are open research questions.
