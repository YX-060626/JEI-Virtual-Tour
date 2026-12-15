using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static partial class JEIStructureBlockout
{
    const string StoryReportPath = "Documentation/MissingArchive/Runtime";
    const string StoryVerificationKey = "JEI.MissingArchive.Verify";
    const string ContinueTerminalLabel = "CONTINUE →";
    const string AcceptTerminalLabel = "ACCEPT MISSION →";
    const string RestoreTerminalLabel = "RESTORE ARCHIVE →";
    const string FreeExploreLabel = "Continue Exploring →";
    static IEnumerator<Func<bool>> storyChecks;
    static Func<bool> storyWait;
    static double storyDeadline;
    static bool storyAsyncCompilation;

    [MenuItem("Tools/JEI/Story/Verify and Capture Play Mode")]
    public static void VerifyMissingArchive()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save the open scene and exit Play Mode first.");
        if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
        JEIMissingArchiveSetup.Configure();
        Directory.CreateDirectory(StoryReportPath);
        File.WriteAllText(StoryReportPath + "/Verification.txt", "The Missing Archive — Unity Play Mode verification\n");
        SessionState.SetBool(StoryVerificationKey, true);
        SessionState.SetBool(StoryVerificationKey + ".Async", ShaderUtil.allowAsyncCompilation);
        ShaderUtil.allowAsyncCompilation = false;
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void RegisterStoryVerification() => EditorApplication.update += PollStoryVerification;

    static void PollStoryVerification()
    {
        if (!SessionState.GetBool(StoryVerificationKey, false) || !EditorApplication.isPlaying || Time.frameCount < 8) return;
        try
        {
            if (storyChecks == null)
            {
                storyChecks = StoryChecks();
                ShaderUtil.allowAsyncCompilation = false;
                Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(window => window.GetType().Name == "GameView")?.Focus();
                storyDeadline = EditorApplication.timeSinceStartup + 150;
            }
            if (EditorApplication.timeSinceStartup > storyDeadline) throw new TimeoutException("Timed out during story verification. See the last recorded stage.");
            if (storyWait != null && !storyWait()) return;
            if (storyChecks.MoveNext()) { storyWait = storyChecks.Current; return; }
            FinishStoryCheck(true);
        }
        catch (Exception exception)
        {
            StoryReport("FAIL — " + exception);
            Debug.LogException(exception);
            FinishStoryCheck(false);
        }
    }

    static void FinishStoryCheck(bool passed)
    {
        storyChecks?.Dispose();
        storyChecks = null;
        storyWait = null;
        SessionState.SetBool(StoryVerificationKey, false);
        storyAsyncCompilation = SessionState.GetBool(StoryVerificationKey + ".Async", true);
        ShaderUtil.allowAsyncCompilation = storyAsyncCompilation;
        StoryReport(passed ? "PASS — Story flow complete." : "Verification stopped after a failure.");
        EditorApplication.ExitPlaymode();
    }

    static IEnumerator<Func<bool>> StoryChecks()
    {
        var view = GetSixFloorTour();
        var hud = view.GetComponent<JEITourHUD>();
        var tour = view.walkPlayer.GetComponent<JEITourController>();
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var buses = Enum.GetValues(typeof(JEIAudioBus)).Cast<JEIAudioBus>().ToArray();
        var originalVolumes = buses.Select(JEIAudio.GetVolume).ToArray();
        var hadVolume = buses.Select(bus => PlayerPrefs.HasKey("TheMissingArchive.Audio." + bus)).ToArray();
        var cues = new Dictionary<JEISound, int>();
        int CueCount(JEISound sound) => cues.TryGetValue(sound, out int count) ? count : 0;
        void CountCue(JEISound sound) => cues[sound] = CueCount(sound) + 1;
        JEIAudio.CuePlayed += CountCue;
        try
        {
            StoryReport($"Unity {Application.unityVersion}, Game View {Screen.width} × {Screen.height}.");
            var photos = JEIArchiveCatalog.Load();
            var photoIds = new HashSet<string>();
            foreach (var photo in photos.SelectMany(group => group))
            {
                RequireAfterHours(photoIds.Add(photo.id) && photo.texture && photo.thumbnail, "Invalid photo: " + photo.id);
                Resources.UnloadAsset(photo.texture);
            }
            RequireAfterHours(photoIds.Count == 29, "The supplied archive should contain 29 unique photos.");
            RequireAfterHours(photos[0][0].id == "Exterior.aerial_view" && photos[5].Length == 8,
                "The aerial image must open Exterior Architecture and the event collection must contain eight photos.");
            StoryReport("PASS — 29 original textures and thumbnails, six categories, unique IDs.");
            yield return () => !ShaderUtil.anythingCompiling;
            yield return StoryDelay(.35);
            RequireAfterHours(hud.IsMainMenuVisible && !view.IsWalking, "Main menu must appear before the story.");
            RequireAfterHours(JEIAudio.HasMixer && JEIAudio.CurrentScene == JEIAudioScene.MainMenu &&
                Enum.GetValues(typeof(JEISound)).Cast<JEISound>().All(JEIAudio.HasClip),
                "The four mixer buses or audio assets did not load.");
            RequireAfterHours(!AssetDatabase.IsValidFolder("Assets/Resources/JEIAudio/Music") &&
                !UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                    .Any(v => v.outputAudioMixerGroup && v.outputAudioMixerGroup.name == "Music"),
                "A background score or music voice remains in the game.");
            StoryReport("PASS — No music resources or background music sources.");
            VerifyOneCamera();
            StoryShot("01_Main_Menu");
            yield return StoryDelay(.30);
            ClickStoryButton("How to Play", checkHit: true);
            yield return StoryDelay(.28);
            VerifyTourGuide(hud);
            StoryShot("26_How_To_Play");
            yield return StoryDelay(.25);
            ClickStoryButton("Back", checkHit: true);
            yield return StoryDelay(.28);
            ClickStoryButton("Settings", checkHit: true);
            yield return StoryDelay(.27);
            ClickStoryButton("Audio", checkHit: true);
            yield return StoryDelay(.27);
            var masterVolume = StorySlider("Master Volume Slider");
            masterVolume.value = 0;
            RequireAfterHours(JEIAudio.TryGetMixerVolume(JEIAudioBus.Master, out float muteDb) && muteDb <= -79.9f,
                "The 0% master slider must mute the mixer.");
            ClickStoryButton("Restore Defaults", checkHit: true);
            RequireAfterHours(buses.All(bus => Mathf.Approximately(JEIAudio.GetVolume(bus), JEIAudio.DefaultVolume(bus))),
                "Restoring the defaults must update all four mixer settings.");
            StorySlider("Sound Effects Slider").value = 42;
            RequireAfterHours(JEIAudio.TryGetMixerVolume(JEIAudioBus.SFX, out float sfxDb) &&
                Mathf.Abs(sfxDb - 20f * Mathf.Log10(.42f)) < .1f, "Slider changes must immediately reach the mixer.");
            yield return StoryDelay(.30);
            StoryShot("20_Audio_Settings");
            yield return StoryDelay(.30);
            ClickStoryButton("Back", checkHit: true);
            yield return StoryDelay(.27);
            ClickStoryButton("Back", checkHit: true);
            yield return StoryDelay(.27);
            StoryReport("PASS — Four audio buses and every SFX asset loaded. The audio page applies mute, live dB conversion and default volumes.");
            ClickStoryButton("Start Game");
            var opening = view.GetComponent<JEIOpeningDirector>();
            var story = view.GetComponent<JEIStoryGame>();
            var map = view.GetComponent<JEIStoryMap>();
            var archive = view.GetComponent<JEIArchiveUI>();
            RequireAfterHours(opening && story && opening.BlocksGameplay && !tour.enabled && view.IsWalking,
                "Start Game must enter the locked first-person introduction.");
            RequireAfterHours(!opening.HasFlashlight, "The player must start without a flashlight.");
            RequireAfterHours(JEIAudio.CurrentScene == JEIAudioScene.Opening, "The opening must enable indoor ambience.");
            var mainLights = view.floors.Select(level => level.Find("Main Interior Lights").GetComponentsInChildren<Light>()).ToArray();
            RequireAfterHours(mainLights.All(floor => floor.Length > 0 && floor.All(light => Mathf.Approximately(light.intensity, 0f))),
                "Main interior lighting must be off during the outage.");
            StoryReport("PASS — Start triggers the first-person opening, movement locked, flashlight unowned.");
            yield return StoryDelay(.40);
            StoryShot("02_Opening_Fade");
            yield return StoryDelay(1.20);
            StoryShot("03_Opening_First_Person");
            Vector3 startPosition = tour.view.position;
            yield return StoryDelay(1.25);
            RequireAfterHours(Vector3.Distance(startPosition, tour.view.position) > .10f, "Opening camera did not move.");
            StoryShot("04_Camera_Approach");
            yield return () => StoryButton(ContinueTerminalLabel);
            VerifyOneCamera();
            ClickStoryButton(ContinueTerminalLabel, checkHit: true);
            yield return StoryDelay(.28);
            if (StoryButton(ContinueTerminalLabel))
            {
                RequireVisibleStoryText("The archive is missing.");
                RequireVisibleStoryText("Floor 6");
                StoryShot("05_Terminal_System_Error");
                yield return StoryDelay(.30);
                ClickStoryButton(ContinueTerminalLabel, checkHit: true);
            }
            yield return () => StoryButton(AcceptTerminalLabel);
            ClickStoryButton(AcceptTerminalLabel, checkHit: true);
            yield return StoryDelay(.28);
            RequireVisibleStoryText("Avoid Dean Gao.");
            RequireVisibleStoryText("checkpoint");
            RequireVisibleStoryText("Floors 4 and 5");
            StoryShot("06_Accept_Mission");
            RequireAfterHours(StoryButton(AcceptTerminalLabel), "Revealing the terminal text must leave the action available.");
            yield return StoryDelay(.30);
            ClickStoryButton(AcceptTerminalLabel, checkHit: true);
            yield return StoryDelay(1.74);
            StoryShot("07_Flashlight_Pickup");
            yield return () => !opening.BlocksGameplay;
            RequireAfterHours(opening.HasFlashlight && opening.FlashlightOn && tour.enabled && story.Progress.CurrentChapter == JEIArchiveProgress.Chapter.Building,
                "Pickup must enable controls, flashlight and Chapter I.");
            var flashlightProbe = view.floors[0].TransformPoint(new Vector3(-6f, .06f, -4.6f));
            var beam = view.GetComponentsInChildren<Light>(true).Single(light => light.name == "Player flashlight");
            PlaceStoryPlayer(tour, flashlightProbe, flashlightProbe + Vector3.up * 1.65f + Vector3.right);
            RequireAfterHours(Vector3.Distance(tour.view.position, tour.EyePosition) < .03f, "Exploration must begin in first person.");
            PressTourKey(keyboard, Key.V, tour);
            RequireAfterHours(Vector3.Distance(tour.view.position, tour.EyePosition) > .8f,
                "V must move the same camera behind the player.");
            yield return StoryDelay(.12);
            RequireAfterHours(beam.enabled && Vector3.Distance(beam.transform.position, tour.EyePosition) < .65f &&
                Vector3.Distance(beam.transform.position, tour.view.position) > .7f,
                "The third-person flashlight must stay near the player.");
            Vector3 previousBeamDirection = beam.transform.forward;
            Vector3 angledTarget = tour.EyePosition + new Vector3(1f, -.38f, .65f);
            tour.FaceWorldPosition(angledTarget);
            yield return StoryDelay(.12);
            RequireAfterHours(Vector3.Angle(beam.transform.forward, angledTarget - tour.EyePosition) < 1f &&
                Vector3.Angle(previousBeamDirection, beam.transform.forward) > 25f,
                "The active third-person flashlight must follow horizontal turns and vertical aim together.");
            StoryShot("27_Third_Person_Flashlight");
            yield return StoryDelay(.12);
            VerifyOneCamera();
            PressTourKey(keyboard, Key.Tab, view);
            yield return StoryDelay(.1);
            RequireAfterHours(!view.IsWalking && !beam.gameObject.activeInHierarchy,
                "Tab must open the overview and hide the beam there.");
            VerifyOverviewZoom(view);
            VerifyOneCamera();
            PressTourKey(keyboard, Key.Tab, view);
            yield return StoryDelay(.1);
            RequireAfterHours(view.IsWalking && tour.IsThirdPerson && beam.isActiveAndEnabled,
                "Tab must return to third-person exploration with the flashlight on.");
            PressTourKey(keyboard, Key.V, tour);
            yield return StoryDelay(.1);
            RequireAfterHours(!tour.IsThirdPerson && beam.enabled && Vector3.Distance(tour.view.position, tour.EyePosition) < .03f,
                "Switching back must restore the first-person eye position and keep the flashlight on.");
            VerifyOneCamera();
            StoryReport("PASS — V switches perspectives. The third-person flashlight stays near the player and follows yaw and pitch. Tab hides and restores the beam.");
            RequireAfterHours(JEIAudio.CurrentScene == JEIAudioScene.Night, "Pickup must enter the night exploration mix.");
            RequireAfterHours(story.Progress.TrackedGroup == 0, "The HUD must start by tracking the first unfinished objective.");
            var emergencyLights = view.floors.Select(level => level.Find("Emergency Lights").GetComponentsInChildren<Light>()).ToArray();
            RequireAfterHours(emergencyLights.All(floor => floor.Length > 0 && floor.All(light => light.intensity > 0f)),
                "Each floor must retain low-level emergency lighting.");
            StoryReport("PASS — Camera moved, terminal pages accepted, physical pickup enabled flashlight and Chapter I. Emergency lights remained on across all six floors.");
            foreach (var check in VerifyLiftCircuit(view, tour, keyboard, StoryShot)) yield return check;
            StoryReport("PASS — The closed cabin lost power once, held its position, preserved a partial circuit and reopened after repair.");
            VerifyWorldAudioRoutes(view, tour);
            StoryReport("PASS — Physical walking, running, jumping, landing, wood and glass door movements, and lift ride started their intended 3D SFX.");
            StoryReport("PASS — The empty lift closed after its exit delay and stayed parked. The doorway and E key reopened it.");
            StoryReport("PASS — Lower and upper stair flights use their own dry stair recordings. Corridors, sports hall, archive and outdoor surfaces play their own cues.");
            yield return StoryDelay(.28);
            StoryShot("08_Minimap_and_Objectives");
            yield return StoryDelay(.30);
            var ground = view.floors[0];
            PlaceStoryPlayer(tour, ground.TransformPoint(new Vector3(-6f, .04f, -4.4f)),
                ground.TransformPoint(new Vector3(7f, 1.65f, -4.4f)));
            PressTourKey(keyboard, Key.T, opening);
            RequireAfterHours(!opening.FlashlightOn && CueCount(JEISound.FlashlightPickup) == 1 &&
                CueCount(JEISound.FlashlightOn) == 1 && CueCount(JEISound.FlashlightOff) == 1,
                "Pickup and the flashlight's actual toggle must each play one cue.");
            yield return StoryDelay(2.4);
            StoryShot("16_Corridor_Without_Flashlight");
            yield return StoryDelay(.30);
            PressTourKey(keyboard, Key.T, opening);
            RequireAfterHours(opening.FlashlightOn, "The flashlight should switch back on using T.");
            RequireAfterHours(CueCount(JEISound.FlashlightOn) == 2, "The working flashlight switch should click once when turned back on.");
            StoryReport("PASS — Pickup, automatic light-on, manual light-off and manual light-on each play one matching cue.");

            var stacks = view.transform.parent.Find("Story archive paper stacks");
            RequireAfterHours(stacks && stacks.childCount == 6, "The story requires six physical archive stacks.");
            var terminal = opening.ArchiveTerminalTarget;
            RequireAfterHours(terminal && terminal.IsChildOf(view.floors[5]), "Missing sixth-floor archive terminal.");
            AimStoryTarget(view, tour, terminal.TransformPoint(new Vector3(0, .42f, -.04f)), 6);
            if (!story.TryInteract()) throw new InvalidOperationException("The floor-six terminal could not be selected from the tested position.");
            yield return () => opening.ArchiveTerminalVisible && StoryButton("Back");
            RequireAfterHours(story.BlocksGameplay && !StoryButton(RestoreTerminalLabel), "The terminal must block early restoration.");
            StoryShot("09_Floor_6_Archive");
            yield return StoryDelay(.30);
            ClickStoryButton("Back", checkHit: true);
            yield return () => !opening.BlocksGameplay;
            yield return StoryDelay(.16);
            AimStoryTarget(view, tour, stacks.GetChild(3).position, 3);
            RequireAfterHours(!story.TryInteract(), "An unavailable archive must reject interaction.");
            RequireAfterHours(!archive.IsOpen && story.Progress.Collected == 0, "An unopened chapter must not collect photos.");
            StoryReport("PASS — Floor 6 rejects early restoration and Chapter II remains locked.");

            int[] floors = { 1, 1, 2, 3, 4, 5 };
            for (int group = 0; group < stacks.childCount; group++)
            {
                if (group == 3)
                    foreach (var check in VerifyOfficeTrial(view, tour, story, keyboard, StoryShot)) yield return check;
                StoryReport("Checking archive " + stacks.GetChild(group).name);
                var stack = stacks.GetChild(group);
                int before = story.Progress.Collected;
                AimStoryTarget(view, tour, stack.position, floors[group]);
                if (group == 0)
                {
                    StoryShot("10_Glowing_Archive_Stack");
                    yield return StoryDelay(.24);
                    AimStoryTarget(view, tour, stack.position, floors[group]);
                }
                if (!story.TryInteract())
                {
                    Vector3 eye = tour.transform.TransformPoint(Vector3.up * 1.65f);
                    Vector3 delta = stack.position - eye;
                    string hits = string.Join(", ", Physics.RaycastAll(eye, delta.normalized, delta.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Select(hit => hit.collider.name));
                    throw new InvalidOperationException($"No reachable interaction with {stack.name}. " +
                        $"Feet {tour.transform.position}, archive {stack.position}, view dot {Vector3.Dot(tour.view.forward, delta.normalized):F3}, " +
                        $"distance {delta.magnitude:F2}, ray hits [{hits}], locked {story.BlocksGameplay}, " +
                        $"menu {hud.IsMenuOpen}, available {story.Progress.IsAvailable(group)}.");
                }
                RequireAfterHours(archive.IsOpen && story.Progress.Collected == before + 1, "G must display and collect the first photo.");
                if (group == 0)
                {
                    yield return StoryDelay(.28);
                    RequireVisibleStoryText("JEI Building — Aerial View");
                    StoryShot("11_Photo_Viewer");
                    yield return StoryDelay(.30);
                    ClickStoryButton("Hide description", checkHit: true);
                    RequireAfterHours(StoryButton("Show description"), "Hide description did not toggle the caption.");
                    ClickStoryButton("Show description", checkHit: true);
                    PressTourKey(keyboard, Key.Escape, story);
                    RequireAfterHours(!archive.IsOpen && !hud.IsMenuOpen && story.Progress.Collected == before + 1,
                        "Escape must close the viewer and retain progress without pausing.");
                    yield return StoryDelay(.18);
                    AimStoryTarget(view, tour, stack.position, floors[group]);
                    RequireAfterHours(story.TryInteract(), "Opening the first archive again failed.");
                    RequireAfterHours(story.Progress.Collected == before + 2, "Reopening must start at the first unseen photo.");
                }
                while (!story.Progress.IsComplete(group))
                {
                    int count = story.Progress.Collected;
                    int turns = CueCount(JEISound.PageTurn);
                    int previousAcknowledgements = CueCount(JEISound.Confirm);
                    PressTourKey(keyboard, Key.RightArrow, story);
                    RequireAfterHours(story.Progress.Collected == count + 1, "Each new photograph must count exactly once.");
                    RequireAfterHours(CueCount(JEISound.Confirm) == previousAcknowledgements,
                        "Photo navigation must not layer an acknowledgement beep on the paper sound.");
                    RequireAfterHours(CueCount(JEISound.PageTurn) == turns + 1, "A successful photo change must play one paper turn.");
                    if (group == 5 && story.Progress.Count(group) == 3)
                    {
                        yield return StoryDelay(.30);
                        RequireVisibleStoryText(photos[group][2].title);
                        StoryShot("18_Event_Portrait");
                        yield return StoryDelay(.30);
                    }
                    else if (group == 5 && story.Progress.Count(group) == 5)
                    {
                        yield return StoryDelay(.30);
                        RequireVisibleStoryText(photos[group][4].title);
                        StoryShot("19_Event_Gallery");
                        yield return StoryDelay(.30);
                    }
                    else yield return StoryDelay(.09);
                }
                int after = story.Progress.Collected;
                int confirms = CueCount(JEISound.Confirm);
                int completions = CueCount(JEISound.ArchiveComplete);
                int nextObjective = group + 1 < stacks.childCount ? group + 1 : -1;
                RequireAfterHours(story.Progress.TrackedGroup == nextObjective,
                    "Finishing a set must advance the single tracked objective.");
                int endTurns = CueCount(JEISound.PageTurn);
                PressTourKey(keyboard, Key.RightArrow, story);
                RequireAfterHours(CueCount(JEISound.PageTurn) == endTurns, "The end of an archive must not make a page-turn sound.");
                PressTourKey(keyboard, Key.LeftArrow, story);
                RequireAfterHours(story.Progress.Collected == after && CueCount(JEISound.Confirm) == confirms &&
                    CueCount(JEISound.ArchiveComplete) == completions && completions == group + 1,
                    "Revisiting photos must not count or play new collection cues.");
                PressTourKey(keyboard, Key.Escape, story);
                yield return StoryDelay(.16);
                RequireAfterHours(map.CurrentFloor == floors[group], "Map selected the wrong floor.");
                if (group == 0)
                {
                    StoryShot("17_Next_Tracked_Objective");
                    yield return StoryDelay(.30);
                    PressTourKey(keyboard, Key.M, story);
                    RequireAfterHours(map.IsOpen && story.BlocksGameplay, "M must open the full map and block movement.");
                    yield return StoryDelay(.28);
                    StoryShot("12_Full_Map");
                    yield return StoryDelay(.30);
                    ClickStoryButton("2F");
                    PressTourKey(keyboard, Key.M, story);
                    RequireAfterHours(!map.IsOpen, "M must also close the full map.");
                    yield return StoryDelay(.16);
                }
            }
            StoryReport("PASS — Photo navigation plays one paper turn per valid change. Reopening an archive does not repeat a recovery sound.");
            RequireAfterHours(story.Progress.Collected == 29 && story.Progress.CurrentChapter == JEIArchiveProgress.Chapter.ReturnArchives,
                "All chapters must progress to the final delivery, without automatically completing.");
            StoryReport("PASS — All six stacks can be used in their assigned rooms. All 29 photos, partial viewing, duplicate prevention, single-objective advancement and chapter gates.");

            PressTourKey(keyboard, Key.J, story);
            RequireAfterHours(archive.IsOpen && story.BlocksGameplay, "J must open the journal and block movement.");
            yield return StoryDelay(.28);
            StoryShot("13_Archive_Journal");
            yield return StoryDelay(.30);
            PressTourKey(keyboard, Key.Escape, story);
            yield return StoryDelay(.16);
            tour.SetThirdPerson(true);
            AimStoryTarget(view, tour, terminal.TransformPoint(new Vector3(0, .42f, -.04f)), 6);
            Vector3 returnPosition = tour.transform.position;
            Quaternion returnView = tour.view.rotation;
            RequireAfterHours(story.TryInteract(), "The floor-six terminal could not be opened for restoration.");
            yield return () => opening.ArchiveTerminalVisible && StoryButton(RestoreTerminalLabel);
            RequireAfterHours(StoryButton(RestoreTerminalLabel).GetComponentInParent<Canvas>().renderMode == RenderMode.WorldSpace,
                "The submission must be displayed inside the physical monitor.");
            RequireVisibleStoryText("All records recovered.");
            StoryShot("21_Archive_Submission");
            yield return StoryDelay(.30);
            ClickStoryButton(RestoreTerminalLabel, checkHit: true);
            RequireAfterHours(opening.IsEnding && story.BlocksGameplay && JEIAudio.CurrentScene == JEIAudioScene.Restoration,
                "The final restoration sequence must lock input and start its audio cue.");
            yield return StoryDelay(2.6);
            RequireVisibleStoryText("Restoring the archive");
            StoryShot("22_Restoration_Progress");
            yield return () => opening.ArchiveRoomLightsRestored && !opening.EndingExteriorActive;
            yield return StoryDelay(1.40);
            StoryShot("23_Archive_Room_Lit");
            yield return () => opening.EndingExteriorActive;
            VerifyOneCamera();
            yield return StoryDelay(.85);
            StoryShot("24_Campus_Night_Cinematic");
            yield return () => StoryButton(FreeExploreLabel);
            RequireAfterHours(story.Progress.CurrentChapter == JEIArchiveProgress.Chapter.Completed, "Restoration did not complete.");
            RequireAfterHours(opening.RestoredFloorCount == 6 && opening.EndingExteriorActive && JEIAudio.CurrentScene == JEIAudioScene.Complete,
                "All six floors must restore before the exterior finale and outdoor ambience.");
            RequireAfterHours(CueCount(JEISound.Power) == 7, "Expected one archive room and six floor power cues.");
            RequireAfterHours(mainLights.All(floor => floor.All(light => light.intensity > 1f)), "A floor's main interior lights did not restore.");
            RequireAfterHours(tour.view.GetComponent<Camera>().backgroundColor.b > tour.view.GetComponent<Camera>().backgroundColor.r,
                "Restoration must preserve the night camera background.");
            yield return StoryDelay(1.3);
            RequireVisibleStoryText("The memories remain. The lights return.");
            StoryShot("14_Mission_Complete");
            yield return StoryDelay(.30);
            ClickStoryButton(FreeExploreLabel, checkHit: true);
            yield return () => !opening.BlocksGameplay;
            yield return StoryDelay(.35);
            RequireAfterHours(tour.enabled && tour.IsThirdPerson && beam.isActiveAndEnabled &&
                Vector3.Distance(tour.transform.position, returnPosition) < .25f &&
                Quaternion.Angle(tour.view.rotation, returnView) < .1f &&
                !story.BlocksGameplay && story.Progress.Collected == 29 && JEIAudio.CurrentScene == JEIAudioScene.Exploring,
                "Postgame must restore the safe location, chosen camera, flashlight and progress.");
            tour.SetThirdPerson(false);
            if (opening.FlashlightOn) PressTourKey(keyboard, Key.T, opening);
            yield return StoryDelay(.35);
            StoryShot("15_Restored_Exploration");
            yield return StoryDelay(.25);
            PlaceStoryPlayer(tour, ground.TransformPoint(new Vector3(-6f, .04f, -4.4f)),
                ground.TransformPoint(new Vector3(7f, 1.65f, -4.4f)));
            yield return StoryDelay(.35);
            StoryShot("25_Restored_Corridor_No_Torch");
            StoryReport("PASS — World-space submission, staged restoration, six lit floors, single-camera exterior finale and free exploration preserve 29 photos.");
            yield return StoryDelay(.30);
            PressTourKey(keyboard, Key.Escape, hud);
            RequireAfterHours(hud.IsPaused && JEIAudio.IsPaused, "Escape must pause movement and the gameplay audio mix.");
            yield return StoryDelay(.28);
            ClickStoryButton("How to Play", checkHit: true);
            yield return StoryDelay(.28);
            VerifyTourGuide(hud);
            ClickStoryButton("Back", checkHit: true);
            yield return StoryDelay(.28);
            StoryReport("PASS — Both How to Play entry points list V, and the ending returns to the chosen perspective.");
            ClickStoryButton("Settings", checkHit: true);
            yield return StoryDelay(.28);
            ClickStoryButton("Audio", checkHit: true);
            yield return StoryDelay(.28);
            RequireAfterHours(hud.IsPaused && JEIAudio.IsPaused && StorySlider("Sound Effects Slider").value == 42f,
                "Pause settings must retain the selected audio volume without resuming gameplay.");
            ClickStoryButton("Back", checkHit: true);
            yield return StoryDelay(.28);
            ClickStoryButton("Back", checkHit: true);
            yield return StoryDelay(.28);
            int sceneHandle = hud.GetInstanceID();
            ClickStoryButton("Restart Game");
            yield return () => UnityEngine.Object.FindFirstObjectByType<JEITourHUD>()?.GetInstanceID() != sceneHandle;
            yield return () => UnityEngine.Object.FindFirstObjectByType<JEIStoryGame>()?.Progress != null;
            var restarted = UnityEngine.Object.FindFirstObjectByType<JEIStoryGame>();
            RequireAfterHours(restarted.BlocksGameplay && restarted.Progress.Collected == 0 && restarted.Progress.CurrentChapter == JEIArchiveProgress.Chapter.Opening,
                "Restart must reset progress and replay the opening.");
            RequireAfterHours(Mathf.Approximately(JEIAudio.GetVolume(JEIAudioBus.SFX), .42f)
                && JEIAudio.CurrentScene == JEIAudioScene.Opening && UnityEngine.Object.FindObjectsByType<JEIAudio>(FindObjectsSortMode.None).Length == 1,
                "Restart must retain saved volume and use one new opening mix.");
            StoryReport("PASS — Restart reloads the story with zero photos and starts the opening.");
            var restartHud = UnityEngine.Object.FindFirstObjectByType<JEITourHUD>();
            yield return () => StoryButton(ContinueTerminalLabel);
            ClickStoryButton(ContinueTerminalLabel);
            yield return StoryDelay(.20);
            if (StoryButton(ContinueTerminalLabel)) ClickStoryButton(ContinueTerminalLabel);
            yield return () => StoryButton(AcceptTerminalLabel);
            ClickStoryButton(AcceptTerminalLabel);
            yield return StoryDelay(.20);
            if (StoryButton(AcceptTerminalLabel)) ClickStoryButton(AcceptTerminalLabel);
            yield return () => !restarted.BlocksGameplay;
            var secondView = restartHud.GetComponent<JEIStructureView>();
            var secondTour = secondView.walkPlayer.GetComponent<JEITourController>();
            var secondDirector = secondView.GetComponent<JEIOpeningDirector>();
            for (int group = 0; group < photos.Length; group++)
            for (int index = 0; index < photos[group].Length; index++)
                RequireAfterHours(restarted.Progress.MarkViewed(group, index), "Preparing the skip verification failed.");
            AimStoryTarget(secondView, secondTour, secondDirector.ArchiveTerminalTarget.TransformPoint(new Vector3(0, .42f, -.04f)), 6);
            RequireAfterHours(restarted.TryInteract(), "The terminal could not open in the fresh playthrough.");
            yield return () => secondDirector.ArchiveTerminalVisible && StoryButton(RestoreTerminalLabel);
            ClickStoryButton(RestoreTerminalLabel, checkHit: true);
            PressTourKey(keyboard, Key.Escape, restarted);
            yield return () => secondDirector.EndingExteriorActive && !secondDirector.IsEnding && StoryButton(FreeExploreLabel);
            RequireAfterHours(secondDirector.RestoredFloorCount == 6 && restarted.Progress.CurrentChapter == JEIArchiveProgress.Chapter.Completed,
                "Skipping the cinematic must complete all light circuits and retain the ending.");
            yield return StoryDelay(1.3);
            ClickStoryButton(FreeExploreLabel, checkHit: true);
            yield return () => !secondDirector.BlocksGameplay;
            yield return StoryDelay(.25);
            StoryReport("PASS — Skipping the cinematic still restored all six floors and returned the player to exploration.");
            PressTourKey(keyboard, Key.Escape, restartHud);
            RequireAfterHours(restartHud.IsPaused, "The restarted tour must pause.");
            ClickStoryButton("Quit Game");
            yield return () => UnityEngine.Object.FindFirstObjectByType<JEITourHUD>()?.IsMainMenuVisible == true;
            RequireAfterHours(JEIAudio.CurrentScene == JEIAudioScene.MainMenu && !JEIAudio.IsPaused,
                "Quitting the tour must return to the main-menu audio state.");
            StoryReport("PASS — The pause menu's Quit Game returns to the title screen.");
        }
        finally
        {
            JEIAudio.CuePlayed -= CountCue;
            for (int i = 0; i < buses.Length; i++)
            {
                JEIAudio.SetVolume(buses[i], originalVolumes[i]);
                if (!hadVolume[i]) PlayerPrefs.DeleteKey("TheMissingArchive.Audio." + buses[i]);
            }
            JEIAudio.Save();
            InputSystem.RemoveDevice(keyboard);
        }
    }

    static IEnumerable<Func<bool>> VerifyOfficeTrial(JEIStructureView view, JEITourController tour,
        JEIStoryGame story, Keyboard keyboard, Action<string> shot)
    {
        Transform floor = view.floors[2];
        var doors = floor.Find("10_Room_Openings").GetComponentsInChildren<JEIRoomDoor>();
        var office = doors.Single(d => d.transform.parent.name.StartsWith("03-N04 "));
        var archive = doors.Single(d => d.transform.parent.name.StartsWith("03-S01 "));
        var room = floor.Find("06_Furnished_Rooms").Cast<Transform>().Single(t => t.name.StartsWith("03-N04__"));
        var key = room.Find("Office computer workstation/Room 3-006 key");
        var note = room.Find("Walnut reception table/Final test note");
        var stack = view.transform.parent.Find("Story archive paper stacks").GetChild(3);
        int before = story.Progress.Collected;
        void Place(float x, float z, Vector3 aim) =>
            PlaceStoryPlayer(tour,floor.TransformPoint(x,.06f,z),aim);
        Func<bool> Press(Key keyCode)
        {
            keyboard.MakeCurrent();
            int queued=Time.frameCount;
            InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keyCode));
            bool released=false;
            return () =>
            {
                if (Time.frameCount<=queued+1) return false;
                if (!released)
                {
                    InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                    released=true;
                }
                return true;
            };
        }
        void Check(bool test,string reason) => RequireAfterHours(test,"Office trial: " + reason);
        void Click(string name)
        {
            var button = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Single(b => b.name==name && b.isActiveAndEnabled);
            Canvas.ForceUpdateCanvases();
            var rect=(RectTransform)button.transform;
            var pointer=new PointerEventData(EventSystem.current)
            {
                button=PointerEventData.InputButton.Left,
                position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))
            };
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer,hits);
            Check(hits.Count>0 && hits[0].gameObject==button.gameObject,"unreachable button " + name);
            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        }

        Check(stack.name.EndsWith("3-006") && floor.InverseTransformPoint(stack.position).z < -6,"incorrect archive location");
        AimStoryTarget(view,tour,stack.position,3);
        Check(!story.TryInteract(),"archive available inside the locked room");
        Place(-12.175f,-4.55f,archive.InteractionPoint);
        yield return StoryDelay(.25);
        Check(JEIRoomDoor.FindLookTarget(tour)==archive && !archive.TryToggle(),"3-006 is not locked");
        yield return StoryDelay(.32);
        shot("Trial_Locked");
        // Reset the floor patrol before relocating the test player across the building.
        // A direct teleport from 3-006 can land inside the active agent in the north hall.
        PlaceStoryPlayer(tour,view.floors[0].TransformPoint(0,.06f,4.6f),office.InteractionPoint);
        yield return StoryDelay(.33);
        Place(8.7f,4.46f,office.InteractionPoint);
        yield return StoryDelay(.18);
        Check(JEIRoomDoor.FindLookTarget(tour)==office && office.TryToggle(),"3-004 entrance");
        yield return () => office.IsOpen;
        Place(8.52f,9.85f,key.position+Vector3.up*.17f);
        yield return StoryDelay(.36);
        shot("Trial_Key");
        yield return Press(Key.E);
        Check(story.BlocksGameplay && !key.gameObject.activeSelf && !office.TryToggle(),"key pickup, blocks="+story.BlocksGameplay+" key="+key.gameObject.activeSelf+" current="+Keyboard.current);
        yield return StoryDelay(.81);
        shot("Trial_Dean");
        yield return () => !story.BlocksGameplay;
        Check(!office.TargetOpen && !office.IsMoving && !office.TryToggle(),"door did not latch");
        Place(8.7f,7.46f,office.InteractionPoint);
        yield return StoryDelay(.27);
        yield return Press(Key.F);
        for (int i=0;i<46;i++) tour.MoveCharacter(Vector2.up,i==3,.02f);
        Check(!office.TargetOpen && floor.InverseTransformPoint(tour.transform.position).z>6,"walk or jump bypass");
        Place(9.12f,9.16f,note.position);
        yield return StoryDelay(.23);
        shot("Trial_Table");
        yield return Press(Key.E);
        yield return StoryDelay(.15);
        RequireVisibleStoryText("YOUR FINAL TEST");
        Check(story.BlocksGameplay,"note not modal");
        shot("Trial_Letter");
        yield return Press(Key.Escape);
        yield return StoryDelay(.18);
        Check(!story.BlocksGameplay,"note exit");
        Place(8.7f,7.43f,office.InteractionPoint-Vector3.right*.42f);
        yield return StoryDelay(.3);
        shot("Trial_Door");
        yield return Press(Key.E);
        yield return StoryDelay(.24);
        Check(story.BlocksGameplay,"puzzle did not open");
        shot("Trial_Rings");
        Transform Ring(int index) => GameObject.Find("Mechanism").transform.Find("Three-ring lock/Ring"+index);
        int Step(int index) => Mathf.RoundToInt(Ring(index).localEulerAngles.z/60)%6;
        int outer=Step(0);
        Check(outer!=0 && Step(1)!=0 && Step(2)!=0,"starting combination");
        Click("Unlock");
        RequireVisibleStoryText("INCORRECT COMBINATION");
        Check(!office.TryToggle(),"incorrect code released door");
        Click("Outer ring clockwise");
        yield return StoryDelay(.37);
        int rotated=Step(0);
        Check(rotated==(outer+5)%6,"clockwise detent");
        yield return Press(Key.Escape);
        yield return StoryDelay(.24);
        Check(!story.BlocksGameplay && !office.TryToggle(),"exit bypass");
        yield return Press(Key.E);
        yield return StoryDelay(.18);
        Check(Step(0)==rotated,"orientation lost");
        Click("Reset");
        yield return StoryDelay(.32);
        Check(Step(0)==outer,"reset state");
        for(int i=0;i<3;i++)
        {
            string name=new[]{"Outer ring","Middle ring","Inner ring"}[i];
            for(int turn=0;turn<5 && Step(i)!=0;turn++)
            {
                Click(name+(Step(i)<=3 ? " clockwise":" counterclockwise"));
                yield return StoryDelay(.35);
            }
            Check(Step(i)==0,"failed to align "+name);
        }
        Click("Unlock");
        yield return Press(Key.Escape);
        yield return StoryDelay(.46);
        RequireVisibleStoryText("ACCESS GRANTED");
        shot("Trial_Solved");
        yield return () => !story.BlocksGameplay;
        Check(office.TryToggle(),"office did not unlock");
        yield return () => office.IsOpen;
        Check(!archive.TryToggle(),"threshold not yet crossed");
        tour.FaceWorldPosition(floor.TransformPoint(8.7f,1.65f,4.5f));
        for(int i=0;i<37;i++) tour.MoveCharacter(Vector2.up,false,.02f);
        yield return StoryDelay(.25);
        Check(floor.InverseTransformPoint(tour.transform.position).z<5.7f,"cannot walk into corridor");
        Check(!key.gameObject.activeSelf && story.Progress.Collected==before,"duplicate key or modified progress");
        Place(8.7f,8.13f,office.InteractionPoint);
        yield return StoryDelay(.25);
        Check(office.IsOpen && !story.BlocksGameplay,"second trap on re-entry");
        var dean = story.GetComponent<JEIDeanDirector>();
        Check(dean.Floor == 3 && !dean.Capturing, "the patrol did not resume on floor 3");
        // Leave and return to avoid teleporting onto the newly resumed patrol.
        // This also verifies that the release persists across floor changes.
        PlaceStoryPlayer(tour,view.floors[0].TransformPoint(0,.06f,4.6f),archive.InteractionPoint);
        yield return StoryDelay(.45);
        Place(-12.175f,-4.56f,archive.InteractionPoint);
        yield return StoryDelay(.25);
        Check(archive.TryToggle(),"3-006 still locked");
        yield return () => archive.IsOpen;
    }

    static void AimStoryTarget(JEIStructureView view, JEITourController tour, Vector3 target, int floor)
    {
        var body = tour.GetComponent<CharacterController>();
        bool wasEnabled = body.enabled;
        Vector3 start;
        body.enabled = false;
        try
        {
            if (!JEIArchivePlacement.TryFindApproach(target, view.floors[floor - 1].position.y, out start))
                throw new InvalidOperationException("No reachable viewpoint for archive at " + target);
        }
        finally { body.enabled = wasEnabled; }
        PlaceStoryPlayer(tour, start, target);
    }

    static void PlaceStoryPlayer(JEITourController tour, Vector3 position, Vector3 target)
    {
        var body = tour.GetComponent<CharacterController>();
        bool wasEnabled = body.enabled;
        body.enabled = false;
        tour.transform.position = position;
        tour.FaceWorldPosition(target);
        body.enabled = wasEnabled;
        Physics.SyncTransforms();
    }

    static Button StoryButton(string label) => UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
        .FirstOrDefault(button => button.isActiveAndEnabled && button.interactable && button.GetComponentInChildren<TMP_Text>()?.text == label);

    static Slider StorySlider(string name) => UnityEngine.Object.FindObjectsByType<Slider>(FindObjectsSortMode.None)
        .First(slider => slider.name == name && slider.isActiveAndEnabled);

    static void ClickStoryButton(string label, bool checkHit = false)
    {
        var button = StoryButton(label);
        if (!button) throw new InvalidOperationException("Missing active story button: " + label);
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        if (checkHit)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            pointer.position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            RequireAfterHours(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
                "The visible button cannot receive a pointer click: " + label);
        }
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    static void VerifyTourGuide(JEITourHUD hud)
    {
        RequireAfterHours(hud.Expanded, "How to Play did not open.");
        VerifyMenuViewport(hud);
        var guide = hud.GetComponentInChildren<JEIGuideArt>();
        RequireAfterHours(guide, "Guide artwork is missing.");
        var labels = guide.GetComponentsInChildren<TMP_Text>();
        foreach (var required in new[] { "YOUR MISSION", "CONTROLS", "EXPLORE & SOLVE", "BEWARE OF THE DEAN",
            "MANAGE YOUR STAMINA", "WASD", "MOUSE", "SHIFT", "SPACE", "V", "F", "E", "G", "J", "T", "M", "TAB", "ESC", "Back" })
            RequireAfterHours(labels.Any(label => label.isActiveAndEnabled && label.text == required),
                "Missing guide heading or control " + required);
        foreach (var label in labels)
        {
            label.ForceMeshUpdate();
            RequireAfterHours(!label.isTextOverflowing, "Guide text overflow: " + label.text);
        }
        foreach (var graphic in new[] { "Dean Gao portrait", "Stamina ring", "Lungs" })
            RequireAfterHours(guide.transform.Find(graphic).GetComponent<RawImage>().texture, "Missing " + graphic);
    }

    static void RequireVisibleStoryText(string text)
    {
        var label = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .FirstOrDefault(item => item.isActiveAndEnabled && item.text.Contains(text, StringComparison.Ordinal));
        RequireAfterHours(label, "Missing visible text: " + text);
        label.ForceMeshUpdate();
        RequireAfterHours(!label.isTextOverflowing, "The label overflows at " + Screen.width + " × " + Screen.height + ": " + text);
    }

    static Func<bool> StoryDelay(double seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        int frame = Time.frameCount;
        return () => Time.frameCount > frame && EditorApplication.timeSinceStartup >= until;
    }

    static void VerifyOverviewZoom(JEIStructureView view)
    {
        var mouse = InputSystem.AddDevice<Mouse>();
        float initial = view.distance;
        try
        {
            void Scroll(float notches)
            {
                mouse.MakeCurrent();
#if UNITY_EDITOR_WIN
                if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
                    notches *= 120f;
#endif
                InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState
                    { scroll = new Vector2(0f, notches) });
                InputSystem.Update();
                view.SendMessage("Update");
                view.SendMessage("LateUpdate");
            }

            Scroll(1f);
            RequireAfterHours(view.distance < initial - .5f &&
                Mathf.Abs(Vector3.Distance(view.transform.position, view.target.position) - view.distance) < .01f,
                "A normalized scroll tick must visibly zoom the overview camera in.");
            Scroll(-1f);
            RequireAfterHours(Mathf.Abs(view.distance - initial) < .01f,
                "The opposite scroll tick must restore the original orbit distance.");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            view.distance = initial;
            view.SendMessage("LateUpdate");
        }
    }

    static void StoryShot(string name) => ScreenCapture.CaptureScreenshot($"{StoryReportPath}/{name}.png");

    static void StoryReport(string line) => File.AppendAllText(StoryReportPath + "/Verification.txt", line + "\n");
}
