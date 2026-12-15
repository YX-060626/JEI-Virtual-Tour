# The Missing Archive

Open `Assets/Scenes/JEI_Floor_Structure.unity` in Unity 6000.3.27f2. **Start Game** begins in first person at the ground-floor terminal. During exploration, press **V** to switch views and **Tab** to open the building overview. The fictional outage is part of the game story.

## Archive locations

| Chapter | Collection point | Photos |
| --- | --- | ---: |
| I | 1-005, Teachers Office | 5 |
| I | 1-004, Seminar Room | 5 |
| I | 2-001, Large Classroom | 3 |
| II | 3-006, Research Office | 3 |
| II | Floor 4, reading desk behind the elevator | 5 |
| III | Floor 5, spectator bench | 8 |
| Finale | Floor 6, archive terminal | 0 |

The catalog contains 29 photographs, including the aerial view as the first Exterior Architecture slide and eight images from the supplied campus-event set. `Assets/Resources/Art/ArchivePhotos` contains the original bytes and `ArchiveThumbnails` contains the corresponding thumbnails. Unity imports the source photos at up to 2048 pixels on the longest edge and preserves their aspect ratios. See [Campus event photo sources](EventPhotoSources.md) for dates and archived captions. The source photos depict the real institute. The story and collection locations are fictional.

### Dean Gao’s office

On Floor 3, try the door to 3-006 with **F**. Find the brass key in Dean Gao’s office (3-004). Taking it with **E** starts a one-time encounter. Read the letter on the reception table with **E**, then examine the lock on the inside of the door with **E**. The pointer stays still. Click a ring to turn clockwise, right-click to reverse, or use the paired arrow controls. **Reset** returns to the initial arrangement. **Esc** keeps the current angles. Once the lock opens, use **F** and step out into the corridor. The key and solved door last until a new game.

The office uses the existing north office fit-out and door in the third-floor generator. The archive uses the south research office. No new floor geometry or navigation bake is required. The lock artwork is original. The prop and puzzle share the same textures in `Assets/Resources/OfficeTrial`.

The HUD and map track one unfinished objective at a time. Completing the tracked set brings up the next set. Completing every set in a chapter unlocks the next chapter. Other unfinished sets in the current chapter remain available if the player reaches them first.

During the outage, low-level ambient light and emergency lights along both corridors keep navigation points visible. The entrance terminal has a separate warm desk light. The main interior lights come on floor by floor after the archive is restored.

The Floor 6 computer shows the archive count on its own screen. Restore Archive verifies the records in five steps, illuminates the archive room and then brings Floors 6 through 1 back online over an exterior night shot. Press Esc or select **Skip cinematic** to go directly to the completed state. **Continue Exploring** returns to the saved perspective, position and viewing direction in the same scene.

**Settings → Audio** is available from the main and pause menus. The four faders take effect immediately and are saved for the next launch. The game uses environmental sound and action cues throughout the story. See the [audio inventory and source information](Audio/README.md).

## Files

| Area | Files |
| --- | --- |
| Menu and existing controls | `JEITourHUD.cs`, `JEIRoomInteraction.cs`, `JEILiftController.cs` |
| Story and interface | `JEIStoryGame.cs`, `JEIOpeningDirector.cs`, `JEIStoryDialog.cs`, `JEICinematicUI.cs` |
| Lighting restoration | `JEIRestoredLighting.cs` |
| Mixer, sound and UI feedback | `JEIAudio.cs`, `JEIAudioSetup.cs`, `JEIAudioUI.cs`, `Assets/Resources/JEIAudio` |
| Spatial sound and movement | `JEIWalkingAudio.cs`, `JEITourController.cs`, `JEIRoomDoor.cs`, `JEIGlassOfficeDoor.cs`, `JEILiftController.cs` |
| Archive and progress | `JEIArchiveCatalog.cs`, `JEIArchiveProgress.cs`, `JEIArchivePlacement.cs`, `JEIArchiveUI.cs` |
| Map | `JEIStoryMap.cs` |
| Project and build integration | `JEIMissingArchiveSetup.cs`, `JEIArchivePrefabBuild.cs`, `JEIArchiveTextureImport.cs`, `JEIAfterHoursBuild.cs`, `JEITourPerformanceSetup.cs`, `JEIStructureBlockout.cs` |
| Runtime validation and capture | `JEIMissingArchiveVerification.cs`, `JEIWorldAudioVerification.cs` |

The paper prefab and URP lighting settings are configured through **Tools → JEI → Story → Configure The Missing Archive**. In Edit Mode, **Tools → JEI → Story → Verify and Capture Play Mode** runs the story checks in the main scene and writes a report and captures in `Runtime/`. The verifier moves the player to safe positions near collection points to exercise the actual interaction and UI. The press-to-view flow still uses the existing doors, stairs and lifts during normal play.

## Play Mode captures

- [Opening terminal](Runtime/05_Terminal_System_Error.png)
- [Mission instructions](Runtime/06_Accept_Mission.png)
- [First slide in the exterior gallery](Runtime/11_Photo_Viewer.png)
- [Portrait photograph](Runtime/18_Event_Portrait.png)
- Manle Music Festival gallery slide at [1080p](Runtime/19_Event_Gallery_1080p.png), [1440p](Runtime/19_Event_Gallery_1440p.png) and [4K](Runtime/19_Event_Gallery.png)
- [Corridor with the flashlight switched off](Runtime/16_Corridor_Without_Flashlight.png)
- [The next objective and its minimap marker after collecting the first set](Runtime/17_Next_Tracked_Objective.png)
- [First-floor plan and current objective](Runtime/12_Full_Map.png)
- [Floor 6 submission screen](Runtime/21_Archive_Submission.png) and [restoration progress](Runtime/22_Restoration_Progress.png)
- [Archive room relit](Runtime/23_Archive_Room_Lit.png) and [exterior lighting sequence](Runtime/24_Campus_Night_Cinematic.png)
- [Archive restoration ending at 1080p](Runtime/14_Mission_Complete_1080p.png), [1440p](Runtime/14_Mission_Complete_1440p.png) and [4K](Runtime/14_Mission_Complete.png)
- [Floor 6 terminal after restoration](Runtime/15_Restored_Exploration.png)
- [Audio settings](Runtime/20_Audio_Settings.png)
- [Play Mode results at all three resolutions](Runtime/Verification.txt)
