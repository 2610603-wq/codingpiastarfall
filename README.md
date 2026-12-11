# STARFALL — Unity 2022.3.20f1

## Open
1. Extract the ZIP and open the `STARFALL_Unity` folder in Unity Hub.
2. Wait for import to finish.
3. Open `Assets/Scenes/Main.unity` and press Play.

## Controls
- Move: WASD / arrow keys
- Fire: Space / Z / left mouse button
- Pause: Escape
- Hold right mouse button and move the mouse to steer

## This update
- Background now scales responsively to cover the entire camera view on different screen aspect ratios. It crops a little at the edges instead of leaving empty bars.
- Added a BASE HP meter, starting at 100%.
- Each normal enemy robot that escapes past the bottom edge reduces BASE HP by 20%.
- Enemy collision and hostile projectiles still damage the player and now also reduce BASE HP by 15%.
- Game over occurs when either player lives or BASE HP reaches zero.

## Verification
ZIP integrity, required files, sprite importer metadata, and manifest JSON were checked. This project has not been compiled or play-tested in the Unity Editor in this environment.
