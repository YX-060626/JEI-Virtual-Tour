# Elevator power failure

## Playing the encounter

Step clear of the threshold. Choosing a floor starts the usual door cycle. On the first eligible boarding only, the doors also close after 2.5 seconds inside without a choice. An obstruction reopens the doors. Power fails after both the cabin and landing doors shut, before the drive starts.

Walk to the selector beside the doors and press **E**. Click any tile to turn it a quarter turn clockwise. Route the green feed from the upper left to the lower right. Both ends of each joint must match. Spare grey lines can stay disconnected. **Reset Circuit** restores the scrambled starting layout. **Esc** leaves the panel with all rotations saved. Press **Esc** again in the cabin to pause the game.

Power returns automatically when the path is continuous. The car travels to the selected floor or opens at the boarding floor if no destination was chosen. The puzzle can occur once per playthrough. Restarting starts a fresh session. A chase during boarding exempts the entire ride, even if line of sight is lost before closure. The next safe boarding remains eligible. Free exploration after the ending is always exempt.

## Integration

- `JEILiftController` retains the original car, door interlocks, passenger handoff and drive. Its PowerFailure phase rejects calls, floor selections and travel until the repair callback.
- `JEILiftFault` uses the existing selector, cabin downlight, diffuser, story objectives and modal controls. No saved scene changes or new inspector assignments are needed. The overlay is created on first use.
- `JEILiftCircuit` creates a valid path before scrambling. A flood fill checks adjacent ports, board boundaries and both external contacts. `JEICircuitPanel` renders shared textures for straight and curved traces.
- `JEIDeanDirector` freezes movement and suppresses capture during the outage. `JEIDeanSound` ducks the music while keeping the exploration track running. The story owns input and the temporary objective without advancing the archive chapters.

## Audio sources

All new clips are under `Assets/Resources/JEIAudio/SFX/Elevator/`.

| Clip | Source |
| --- | --- |
| LiftTrip.wav | Original synthetic breaker trip, damped tones and noise |
| LiftStatic.wav | Original synthetic electrical hum and intermittent static loop |
| LiftWarning.wav | Local Windows speech synthesis, Microsoft Zira Desktop, English warning supplied for this scene |
| LiftRestored.wav | Local Windows speech synthesis, Microsoft Zira Desktop, English restoration message supplied for this scene |

Existing cues provide the mechanical click, stinger and power-up. No music files were changed. The two spoken clips can be replaced by recordings with the same file names. Their clip durations control the subtitles and the post-repair hold.

## Regression check

Run **Tools → JEI → Story → Verify and Capture Play Mode** from the saved building scene. The elevator section checks 5,000 seeds, door obstruction, closed landings, disabled controls, emergency light, panel raycasts, quarter turns, pause, reopening, reset, solution and return of the original light. It solves from rendered tile orientations. The normal story verification then continues through the original lift and archive checks.

For a manual check, board while pursued on Floor 2 or 3. Ride away, step fully out and re-enter when safe. The first ride should be uninterrupted. During the failure, exit the panel and restart from the pause menu. Check that the alarm has stopped and the next new game is eligible again.
