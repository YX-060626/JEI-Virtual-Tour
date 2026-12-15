using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static partial class JEIStructureBlockout
{
    const string AfterHoursPreviewPath = "Documentation/AfterHours/Runtime";
    const string AfterHoursRuntimeKey = "JEI.AfterHours.RuntimeVerification";
    static int afterHoursStage;
    static int lastAfterHoursFrame = -1;
    static int previousHudId;
    static double nextAfterHoursCheck;
    static double afterHoursDeadline;

    [MenuItem("Tools/JEI/After Hours/Verify and Capture Play Mode")]
    public static void VerifyAndCaptureAfterHours()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty ||
            SceneManager.GetActiveScene().path != ScenePath)
            throw new InvalidOperationException("Open the saved structure scene in Edit Mode first.");

        VerifyAfterHoursGeometry(GetSixFloorTour());
        Directory.CreateDirectory(AfterHoursPreviewPath);
        afterHoursStage = 0;
        lastAfterHoursFrame = -1;
        nextAfterHoursCheck = afterHoursDeadline = 0;
        SessionState.SetBool(AfterHoursRuntimeKey, true);
        File.WriteAllText(AfterHoursPreviewPath + "/Verification.txt", "Waiting for Play Mode.");
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void RegisterAfterHoursVerification() => EditorApplication.update += PollAfterHoursVerification;

    static void PollAfterHoursVerification()
    {
        if (!SessionState.GetBool(AfterHoursRuntimeKey, false) || !EditorApplication.isPlaying ||
            Time.frameCount < 8 || Time.frameCount == lastAfterHoursFrame)
            return;

        lastAfterHoursFrame = Time.frameCount;
        double now = EditorApplication.timeSinceStartup;
        if (afterHoursDeadline == 0)
        {
            afterHoursDeadline = now + 150;
            nextAfterHoursCheck = now + .7;
        }
        if (now < nextAfterHoursCheck) return;

        try
        {
            if (now > afterHoursDeadline) throw new TimeoutException("The Play Mode check did not finish.");
            var view = GetSixFloorTour();
            var hud = view.GetComponent<JEITourHUD>();
            var tour = view.walkPlayer.GetComponent<JEITourController>();
            if (!hud) throw new InvalidOperationException("The After Hours menu is missing.");

            switch (afterHoursStage)
            {
                case 0:
                    if (ShaderUtil.anythingCompiling) return;
                    RequireAfterHours(hud.IsMainMenuVisible && hud.MenuCamera && hud.MenuCamera.enabled && !view.IsWalking,
                        "Startup must show the main menu with its own camera.");
                    VerifyMenuViewport(hud);
                    VerifyOneCamera();
                    CaptureGame("Main_Menu");
                    break;

                case 1:
                    Resources.FindObjectsOfTypeAll<EditorWindow>()
                        .FirstOrDefault(window => window.GetType().Name == "GameView")?.Focus();
                    VerifyDevelopmentTeam(hud);
                    ChooseAfterHours(hud, "How to Play");
                    RequireAfterHours(hud.Expanded, "Main menu controls did not open.");
                    VerifyMenuViewport(hud);
                    ChooseAfterHours(hud, "Back");
                    ChooseAfterHours(hud, "Start Game");
                    RequireAfterHours(view.IsWalking && !hud.IsMenuOpen && !hud.MenuCamera.enabled,
                        "Start Game must enter exploration and deactivate the menu camera.");
                    VerifyOneCamera();
                    break;

                case 2:
                    VerifyRoomDoorInteraction(view);
                    VerifyLiftRuntime(view);
                    Cursor.lockState = CursorLockMode.Locked;
                    var performance = view.GetComponent<JEITourPerformance>();
                    if (performance)
                    {
                        bool smooth = performance.IsSmoothMode;
                        SimulateAfterHoursKey(Key.P, performance);
                        RequireAfterHours(performance.IsSmoothMode != smooth, "P did not switch the visual quality.");
                        SimulateAfterHoursKey(Key.P, performance);
                        bool stats = performance.StatsVisible;
                        SimulateAfterHoursKey(Key.O, performance);
                        RequireAfterHours(performance.StatsVisible != stats, "O did not toggle the FPS display.");
                        SimulateAfterHoursKey(Key.O, performance);
                        RequireAfterHours(performance.IsSmoothMode == smooth && performance.StatsVisible == stats,
                            "The display shortcuts did not restore the original settings.");
                    }
                    SimulateAfterHoursKey(Key.LeftShift, tour);
                    RequireAfterHours(tour.IsRunning && VisibleAfterHoursText(hud, "RUNNING"),
                        "Shift did not start running and show its notice.");
                    break;

                case 3:
                    RequireAfterHours(!VisibleAfterHoursText(hud, "RUNNING"), "The running notice did not fade out.");
                    SimulateAfterHoursKey(Key.RightShift, tour);
                    RequireAfterHours(!tour.IsRunning && VisibleAfterHoursText(hud, "WALKING"),
                        "Shift did not restore walking and show its notice.");
                    SimulateAfterHoursKey(Key.Tab, view);
                    RequireAfterHours(!view.IsWalking, "Tab did not enter the overview.");
                    SimulateAfterHoursKey(Key.Digit6, view);
                    RequireAfterHours(view.SelectedFloor == 6, "Sixth-floor isolation failed.");
                    RequireAfterHours(!view.roof.GetComponentsInChildren<Renderer>(true).Any(renderer => renderer.enabled),
                        "The roof obstructs the sixth-floor cutaway.");
                    RequireAfterHours(view.floors[5].GetComponentsInChildren<Renderer>().Any(renderer => renderer.enabled),
                        "The archive is not visible in sixth-floor isolation.");
                    SimulateAfterHoursKey(Key.Digit0, view);
                    RequireAfterHours(view.SelectedFloor == 0, "Could not restore all floors.");
                    SimulateAfterHoursKey(Key.R, view);
                    RequireAfterHours(!view.RoofVisible, "R did not hide the roof.");
                    SimulateAfterHoursKey(Key.Tab, view);
                    RequireAfterHours(view.IsWalking && view.RoofVisible, "Walking did not restore the complete building.");
                    VerifyOneCamera();
                    CaptureAfterHoursModel(view);
                    break;

                case 4:
                    SimulateAfterHoursKey(Key.Escape, hud);
                    RequireAfterHours(hud.IsMenuOpen && Mathf.Approximately(Time.timeScale, 0f),
                        "Escape must pause exploration.");
                    RequireAfterHours(VisibleAfterHoursText(hud, "Game Paused"), "Pause title is missing.");
                    break;

                case 5:
                    VerifyMenuViewport(hud);
                    CaptureGame("Pause_Menu");
                    break;

                case 6:
                    ChooseAfterHours(hud, "How to Play");
                    RequireAfterHours(hud.Expanded && Mathf.Approximately(Time.timeScale, 0f),
                        "Pause controls should keep exploration paused.");
                    ChooseAfterHours(hud, "Back");
                    RequireAfterHours(VisibleAfterHoursText(hud, "Game Paused"), "Controls Back did not restore the pause menu.");
                    ChooseAfterHours(hud, "Resume Game");
                    RequireAfterHours(view.IsWalking && !hud.IsMenuOpen && Mathf.Approximately(Time.timeScale, 1f),
                        "Resume Game did not restore exploration.");
                    break;

                case 7:
                    SimulateAfterHoursKey(Key.F1, hud);
                    RequireAfterHours(hud.Expanded, "F1 did not reopen controls.");
                    SimulateAfterHoursKey(Key.Escape, hud);
                    if (hud.IsMenuOpen) ChooseAfterHours(hud, "Resume Game");
                    SimulateAfterHoursKey(Key.Escape, hud);
                    previousHudId = hud.GetInstanceID();
                    ChooseAfterHours(hud, "Restart Game");
                    break;

                case 8:
                    if (hud.GetInstanceID() == previousHudId || !view.IsWalking) return;
                    RequireAfterHours(!hud.IsMenuOpen && !tour.IsRunning &&
                        Mathf.Approximately(Time.timeScale, 1f), "Restart did not reset movement and pause state.");
                    SimulateAfterHoursKey(Key.Escape, hud);
                    previousHudId = hud.GetInstanceID();
                    ChooseAfterHours(hud, "Quit Game");
                    break;

                case 9:
                    if (hud.GetInstanceID() == previousHudId) return;
                    RequireAfterHours(hud.IsMainMenuVisible && hud.MenuCamera.enabled && !view.IsWalking &&
                        Cursor.lockState == CursorLockMode.None, "Quit Game did not return to the main menu in Play Mode.");
                    ChooseAfterHours(hud, "Start Game");
                    RequireAfterHours(view.IsWalking && !hud.IsMenuOpen, "The tour could not start again after Quit Game.");
                    VerifyOneCamera();
                    VerifyCampusMovement(view, tour);
                    CompleteAfterHoursVerification(
                        $"PASS — Unity {Application.unityVersion}, Game view {Screen.width} × {Screen.height}\n" +
                        "PASS — Main menu, team directory, six profiles, controls and pause fit the viewport.\n" +
                        "PASS — Development Team, credits, How to Play, Back and Start Game with one camera and listener.\n" +
                        "PASS — Pressed both Shift keys, Tab, 6, 0, R, Esc and F1 using Input System events. Movement notices faded away.\n" +
                        "PASS — Pause/resume, controls navigation, restart into exploration, quit to main menu, and start again.\n" +
                        "PASS — Existing room door interaction and collision-checked passage.\n" +
                        "PASS — Elevator boarding, rider travel, door interlock and exits across all six floors.\n" +
                        "PASS — Both stairs from the sports hall to the archive and back, archive circulation, and sports hall routes.\n" +
                        "PASS — Both stairwells traversed from floor one to the archive and back. All 24 flights share the terrazzo and nosing palette.\n" +
                        "PASS — All four new glass leaves open clear and allow the player capsule to cross both ways.\n" +
                        "PASS — Continuous campus boundary, locked gate, and ground verified. Actual movement cannot walk, run, or jump through the fence or gate.\n" +
                        "PASS — Captured the front, side, overview, roof, archive, main menu and pause menu from the running Unity scene.");
                    return;
            }

            // Leave the frame visible long enough for Unity to save each ScreenCapture.
            nextAfterHoursCheck = now + (afterHoursStage == 2 ? 1.8 : .6);
            afterHoursStage++;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            CompleteAfterHoursVerification($"FAIL at Play Mode stage {afterHoursStage}: {error}");
        }
    }

    static void RequireAfterHours(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static bool VisibleAfterHoursText(JEITourHUD hud, string text) =>
        hud.GetComponentsInChildren<TMP_Text>().Any(label => label.isActiveAndEnabled && label.text == text);

    static void VerifyDevelopmentTeam(JEITourHUD hud)
    {
        string[] names = { "Xuan You", "Zhining Wang", "Tianrui Hu", "Yuqing Zou", "Pengyang Liu", "Minghong Lin" };
        void CheckPage(int page)
        {
            RequireAfterHours(hud.IsMenuOpen && !hud.IsMainMenuVisible && hud.MenuCamera.enabled,
                "The team pages must keep the tour paused on the menu camera.");
            VerifyMenuViewport(hud);
            RequireVisibleStoryText($"{page + 1:00}  /  07");
            RequireAfterHours((StoryButton("Previous") != null) == (page > 0) &&
                (StoryButton("Next") != null) == (page < names.Length), "Incorrect team page limits.");
            for (int i = 0; i < names.Length; i++)
                RequireAfterHours(VisibleAfterHoursText(hud, names[i]) == (page == 0 || page == i + 1),
                    "Incorrect team member on page " + (page + 1));
            foreach (var text in hud.GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate();
                RequireAfterHours(!text.isTextOverflowing, "Team text overflow: " + text.text);
            }
        }

        ChooseAfterHours(hud, "Development Team");
        CheckPage(0);
        for (int i = 1; i <= names.Length; i++)
        {
            ChooseAfterHours(hud, "Next");
            CheckPage(i);
        }
        ChooseAfterHours(hud, "Previous");
        CheckPage(5);
        ChooseAfterHours(hud, "Team Index");
        ChooseAfterHours(hud, names[2]);
        CheckPage(3);
        SimulateAfterHoursKey(Key.RightArrow, hud);
        CheckPage(4);
        SimulateAfterHoursKey(Key.LeftArrow, hud);
        CheckPage(3);
        SimulateAfterHoursKey(Key.Escape, hud);
        RequireAfterHours(hud.IsMainMenuVisible, "Escape must close a team profile.");
        ChooseAfterHours(hud, "Development Team");
        CheckPage(0);
        ChooseAfterHours(hud, "Credits");
        RequireVisibleStoryText("Kevin MacLeod");
        ChooseAfterHours(hud, "Back");
        CheckPage(0);
        ChooseAfterHours(hud, "Back");
        RequireAfterHours(hud.IsMainMenuVisible, "Team Back must return to the main menu.");
    }

    static void VerifyMenuViewport(JEITourHUD hud)
    {
        Canvas.ForceUpdateCanvases();
        var corners = new Vector3[4];
        foreach (var graphic in hud.GetComponentsInChildren<Graphic>())
        {
            if (graphic is not TMP_Text && !graphic.TryGetComponent<Button>(out _)) continue;
            graphic.rectTransform.GetWorldCorners(corners);
            foreach (var point in corners)
                RequireAfterHours(point.x >= -1f && point.y >= -1f && point.x <= Screen.width + 1f && point.y <= Screen.height + 1f,
                    $"UI element {graphic.name} exceeds the {Screen.width} × {Screen.height} viewport.");
        }
    }

    static void ChooseAfterHours(JEITourHUD hud, string label)
    {
        var button = hud.GetComponentsInChildren<Button>().FirstOrDefault(item =>
            item.interactable && item.GetComponentInChildren<TMP_Text>()?.text == label);
        if (!button) throw new InvalidOperationException("Missing active menu button: " + label);
        button.onClick.Invoke();
    }

    static void SimulateAfterHoursKey(Key key, MonoBehaviour receiver)
    {
        var previousKeyboard = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            keyboard.MakeCurrent();
            PressTourKey(keyboard, key, receiver);
            if (receiver is JEITourController)
                GetSixFloorTour().GetComponent<JEITourHUD>().SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            previousKeyboard?.MakeCurrent();
        }
    }

    static void CaptureGame(string name) =>
        ScreenCapture.CaptureScreenshot($"{AfterHoursPreviewPath}/{name}.png");

    static void VerifyCampusMovement(JEIStructureView view, JEITourController tour)
    {
        var floor = view.floors[0];
        var capsule = tour.GetComponent<CharacterController>();
        Vector3 originalPosition = tour.transform.position;
        Quaternion originalRotation = tour.transform.rotation;
        var north = new Vector3(-8f, 0f, JEIAfterHoursCampus.North);
        var gate = new Vector3(0f, 0f, JEIAfterHoursCampus.South);
        try
        {
            foreach (var edge in new[] { north, gate })
            {
                float direction = Mathf.Sign(edge.z);
                tour.transform.rotation = Quaternion.LookRotation(floor.TransformDirection(Vector3.forward * direction));
                for (int mode = 0; mode < 3; mode++)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    if (tour.IsRunning != (mode > 0)) SimulateAfterHoursKey(Key.LeftShift, tour);
                    RequireAfterHours(tour.IsRunning == (mode > 0), "Could not set the campus movement speed.");
                    float distance = mode == 2 ? 1.1f : 1.55f;
                    Vector3 start = edge - Vector3.forward * (direction * distance);
                    start.y = JEIAfterHoursCampus.Ground + .06f;
                    PlaceProbe(capsule, floor.TransformPoint(start));
                    for (int step = 0; step < 20; step++) tour.MoveCharacter(Vector2.zero, false, .02f);
                    float settledY = tour.transform.position.y;
                    float maxY = settledY;
                    for (int step = 0; step < 65; step++)
                    {
                        tour.MoveCharacter(Vector2.up, mode == 2 && step == 0, .02f);
                        var current = floor.InverseTransformPoint(tour.transform.position);
                        RequireAfterHours(direction * (current.z - edge.z) < 0 && current.y > start.y - .10f,
                            "Player crossed the campus boundary or fell through the ground.");
                        maxY = Mathf.Max(maxY, tour.transform.position.y);
                    }
                    if (mode == 2) RequireAfterHours(maxY > settledY + .25f, "Boundary jump check did not leave the ground.");
                }
            }
        }
        finally
        {
            if (tour.IsRunning) SimulateAfterHoursKey(Key.LeftShift, tour);
            PlaceProbe(capsule, originalPosition);
            tour.transform.rotation = originalRotation;
            tour.FaceWorldPosition(tour.transform.TransformPoint(Vector3.up * 1.65f) + originalRotation * Vector3.forward);
        }
    }

    static void CaptureAfterHoursModel(JEIStructureView view)
    {
        var cameraObject = new GameObject("Temporary After Hours capture camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.62f, .69f, .74f);
        camera.nearClipPlane = .06f;
        camera.farClipPlane = 200;

        void Render(string name, Vector3 position, Vector3 target, float field, bool orthographic = false)
        {
            camera.transform.position = position;
            camera.transform.LookAt(target);
            camera.orthographic = orthographic;
            if (orthographic) camera.orthographicSize = field;
            else camera.fieldOfView = field;
            SaveRender(camera, $"{AfterHoursPreviewPath}/{name}.png", 1700, 1100);
        }

        try
        {
            Render("Front", new Vector3(0, 13.8f, -64), new Vector3(0, 13.1f, 0), 16f, true);
            Render("Side", new Vector3(56, 16, -17), new Vector3(0, 13, 0), 36f);
            Render("Overview", new Vector3(53, 44, -63), new Vector3(0, 9, -1), 39f);
            Render("Roof", new Vector3(19, 59, -31), new Vector3(0, 24, 0), 16.8f, true);
            var floor = view.floors[5];
            Render("Attic_Archive", floor.TransformPoint(new Vector3(6.7f, 1.65f, 4.1f)),
                floor.TransformPoint(new Vector3(-2.4f, 1.1f, 8.35f)), 67f);
            var ground = view.floors[0];
            Render("Campus_Gate", ground.TransformPoint(new Vector3(-6.5f, 3.1f, -32)),
                ground.TransformPoint(new Vector3(0f, 4f, -19)), 65f);
            Render("Side_Glass_Door", ground.TransformPoint(new Vector3(15.4f, 1.62f, 4.60f)),
                ground.TransformPoint(new Vector3(17.85f, 1.22f, 4.60f)), 62f);
            Render("Walnut_Stairs", ground.TransformPoint(new Vector3(16.72f, 1.53f, -2.79f)),
                ground.TransformPoint(new Vector3(15.85f, 2.4f, 1.75f)), 69f);
            CaptureAfterHoursStairFinishes(view);
        }
        finally { Object.DestroyImmediate(cameraObject); }
    }

    static void CompleteAfterHoursVerification(string report)
    {
        SessionState.SetBool(AfterHoursRuntimeKey, false);
        File.WriteAllText(AfterHoursPreviewPath + "/Verification.txt", report + "\n");
        Debug.Log(report);
        EditorApplication.ExitPlaymode();
    }
}
