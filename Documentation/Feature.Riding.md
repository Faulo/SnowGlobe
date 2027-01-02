# Riding and learning

[Game design](index.md) · [Snow-covered Earth](Feature.World.md) · [Art and sound](Feature.Presentation.md)

## What the player should feel

A small correction should change the line immediately and predictably. A longer input should let the rider hold a turn. Speed, slope, and the way the board meets the snow should matter enough that the player can learn to anticipate the result.

*Tony Hawk's Pro Skater 2* sets the bar for control and the view from behind the rider. *Skate* is the reference for how much physical intent a player can express through input.

## Ball controls

The ball stands in for the rider. The same finger controls the slide, crouch and takeoff. Touch anywhere on the 3D terrain to set a neutral point. The camera stays automatic.

| Gesture | Result |
| --- | --- |
| Hold still | Lock rotation and slide while keeping momentum. |
| Pull down | Squash progressively and reduce friction. Full crouch takes 18% of the view height. |
| Ease back up | Stand up without launching. |
| Flick up from less than half crouch | Leap in the direction of travel, using the camera heading at rest. Aim up-left or up-right to angle the boost by up to 45°. Stronger leaps spin faster. |
| Flick up from half crouch or deeper | Jump vertically while keeping horizontal momentum. Stretch tall and narrow on the way up, then return to round at the apex. |
| Lift the finger | Restore normal rolling. Touch again for another takeoff. |

Depth at the start of the flick decides which move to use. Only the upward stroke aims a leap. Sideways drift during a crouch has no effect on a jump. Faster flicks increase takeoff speed. Takeoff requires ground contact. Keeping the finger down through a leap resumes the slide on landing. On a phone, compare two flick speeds from each stance and check whether the visible squash makes the threshold easy to judge.

## Future steering experiments

Try these actions on a wide, gentle slope with a clear runout. Use the same slope to compare different control schemes.

| Player intent | What to try | What the player should notice |
| --- | --- | --- |
| Build speed | Let the board run down the steepest part of the slope | Scenery passes faster and the sound of sliding grows |
| Choose a line | Ease into a turn, hold it, then release | The rider leans and the track draws a continuous arc |
| Manage speed | Finish a turn across the slope | The rider slows enough to line up the next turn |
| Brake | Rotate the board further across the direction of travel and skid | A broader scrape sounds and looks different from a clean carve |
| Link turns | Shift from one edge to the other | The player can trace the transition in the trail behind them |

Compare steering by dragging toward the desired line with controlling how strongly the rider engages each edge. Try both on the same phone and slope. Watch where fingers hide the board, how much thumb travel a correction needs, and what happens when the player lifts a finger.

## Camera

The first camera test uses a rolling ball. Choose a slope on the map and tap **3D**. Check that the view opens downhill, follows changes of direction and stays readable through bounces. Return to **2D** to inspect the ball’s current location, then resume or pan to another slope. See [camera and horizon](Technical.World.md#camera-and-horizon).

Keep the rider and board readable in the lower part of the portrait view, leaving room to see the next turn. Test a sideways skid in particular. If the camera follows the board's nose too closely, the player can lose sight of where they are actually going.

## Learning through play

Let the player experiment first. For example, on a gentle slope, invite her to stop beside a landmark. Let her compare the track from a straight descent with one that curves across the hill. If she needs help, try a short animated arc over the snow before adding words.

Keep text sparse. Support English and German from the first hint. Follow the [menu's locale selection](Technical.UI.md#localization) with English as the fallback. Check that the German text fits in portrait without covering the rider.

## What to watch in a playtest

- Can she pick a side of a landmark and pass it on that side twice?
- Can she slow down on purpose and explain what made it work in her own words?
- After a missed turn, does she want to try again? Can she tell whether the gesture, the camera, or the terrain surprised her?
