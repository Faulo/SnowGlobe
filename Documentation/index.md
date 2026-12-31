# SnowGlobe game design

Imagine opening a map, picking a hill near home, and finding it buried in deep snow. Point the board downhill. Feel the speed build, turn across the slope, and hear the edge bite. Look back and see the shape of the turn written in the snow.

SnowGlobe is a third-person snowboarding game for Android phones, played in portrait orientation with touch controls.

## Who we are designing for

Our first player is a ten-year-old girl who wants to learn to snowboard. *1080° Snowboarding* taught the game's designer the basics of the sport. We want her to discover how the board behaves through play, with a little instruction wherever it fits without interrupting a ride.

## Two design pillars

1. **The board feels right.** Spend most of the design and tuning time on the [rider controller](Feature.Riding.md). Aim for the responsiveness and polish of *Tony Hawk's Pro Skater 2* and the physical connection to the board in *Skate*. The player should be able to repeat a turn on purpose.
2. **The world makes you want to ride.** [Turn real places into snowboarding terrain](Feature.World.md). Streaming geometry gets us the shape of a place. Level design still has to answer a harder question. Where is the fun line through it?

## A ride

1. Choose a place on a world map or ask to start near the phone's current location.
2. Read the slope from behind the rider and pick a line.
3. Steer, control speed, and leave tracks. The rider's pose, the sound of the snow, and the trail show what the board is doing.
4. Keep exploring, try another line, or jump to another place on the map.

## Feature overview

| Area | Design direction | Still open |
| --- | --- | --- |
| [Riding](Feature.Riding.md) | Touch controls, a partly simulated board, and a third-person camera | Gestures, assists, and camera tuning |
| [World](Feature.World.md) | Map selection, optional current location, streamed Earth geometry, deep snow, and tracks | Data source, rideable starts, and how to cross flat ground |
| [Art and sound](Feature.Presentation.md) | Point-filtered textures, a common palette, expressive snow sounds in FMOD, and no music | Avatar source, pixel scale, and sound assets |
| [Learning and language](Feature.Riding.md#learning-through-play) | Minimal text in English and German | When a hint helps and how to select the initial language |
| [Prototype updates](Technical.Android.md) | **Check for updates** follows the installed branch. Switch explicitly between `main` and `develop` | Durable signing key storage, save compatibility, and confirmation on the target phone |

## Proposed first playtest

Start with a short, repeatable slope on the phone. Can a new player deliberately slow down, turn both ways, and tell from the tracks why two runs felt different? Use that same controller on a familiar real hill next. If the second ride feels worse, we can compare the terrain and camera against the first run.

The [technical overview](Technical.md) separates the current project from the proposed prototype work. The first technical test is [Android distribution](Technical.Android.md).
