using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public static partial class JEIStructureBlockout
{
    // Read the rendered pieces and solve independently. This catches mismatches between
    // the electrical graph and what the player sees, without injecting a winning state.
    static int[] SolvePanel(int[] ports)
    {
        int[] turns = new int[16];
        bool Visit(int i, int entry, int visited)
        {
            if (i < 0 || i >= 16 || (visited & (1 << i)) != 0) return false;
            visited |= 1 << i;
            int mask = ports[i];
            for (int t = 0; t < 4; t++, mask = (mask * 2 % 16) + mask / 8)
            {
                if ((entry & mask) == 0) continue;
                int to = mask ^ entry;
                bool found = to switch
                {
                    1 => Visit(i - 4, 4, visited),
                    2 => i == 15 || (i % 4 < 3 && Visit(i + 1, 8, visited)),
                    4 => Visit(i + 4, 1, visited),
                    8 => i % 4 > 0 && Visit(i - 1, 2, visited),
                    _ => false
                };
                if (found) { turns[i] = t; return true; }
            }
            return false;
        }
        RequireAfterHours(Visit(0, 8, 0), "The lift panel must have a valid path.");
        return turns;
    }

    static IEnumerable<Func<bool>> VerifyLiftCircuit(JEIStructureView view, JEITourController tour,
        Keyboard keyboard, Action<string> shot, int destination = 0)
    {
        for (int seed = 0; seed < 5000; seed++)
        {
            var board = new JEILiftCircuit(seed);
            var initialPorts = new int[JEILiftCircuit.Count];
            for (int i = 0; i < initialPorts.Length; i++) initialPorts[i] = board.Ports(i);
            RequireAfterHours(!board.Connected, "Already solved seed " + seed);
            var solution = SolvePanel(initialPorts);
            for (int i = 0; i < solution.Length; i++)
                for (int step = 0; step < solution[i]; step++) board.Rotate(i);
            RequireAfterHours(board.Connected, "Unsolvable seed " + seed);
            board.Reset();
            for (int i = 0; i < initialPorts.Length; i++)
                RequireAfterHours(board.Ports(i) == initialPorts[i], "Bad reset " + seed);
        }
        var lift = FindTourLift(view);
        var body = tour.GetComponent<CharacterController>();
        var cabin = lift.transform.Find("Moving elevator cabin");
        var station = cabin.Find("Floor selector");
        var lamp = cabin.Find("Cabin downlight").GetComponent<Light>();
        Color color = lamp.color;
        float intensity = lamp.intensity;
        var entry = tour.transform.position;
        var facing = tour.EyePosition + tour.view.forward;
        int floor = lift.CurrentFloor;
        Vector3 dock = lift.CabinPosition;
        void Check(bool ok, string message) => RequireAfterHours(ok, "Elevator power: " + message);
        Func<bool> Press(Key key)
        {
            keyboard.MakeCurrent();
            int queued = Time.frameCount;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            bool released = false;
            return () =>
            {
                if (Time.frameCount <= queued + 1) return false;
                if (!released) { InputSystem.QueueStateEvent(keyboard, new KeyboardState()); released = true; }
                return true;
            };
        }
        RawImage Trace(int i) => GameObject.Find("Conduit " + i).GetComponentInChildren<RawImage>();
        int Ports(int i)
        {
            var part = Trace(i);
            int turns = (4 - Mathf.RoundToInt(part.transform.localEulerAngles.z / 90)) % 4;
            int mask = part.texture.name == "Elbow" ? 3 : 10;
            for (int j = 0; j < turns; j++) mask = (mask * 2 % 16) + mask / 8;
            return mask;
        }
        void Click(string name)
        {
            var button = GameObject.Find(name).GetComponent<Button>();
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var e = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(e, hits);
            Check(hits.Count > 0 && hits[0].gameObject == button.gameObject, "unreachable " + name);
            ExecuteEvents.Execute(button.gameObject, e, ExecuteEvents.pointerClickHandler);
        }

        void VerifyLabels(Transform root)
        {
            foreach (var label in root.GetComponentsInChildren<TMPro.TMP_Text>())
            {
                label.ForceMeshUpdate();
                Check(!label.isTextOverflowing, "overflow in " + root.name + " / " + label.text);
            }
        }

        PlaceStoryPlayer(tour, LiftProbePosition(dock.y + .08f, LiftCorridorProbeZ), station.position);
        Check(lift.TryCall(), "call failed");
        AdvanceLiftUntil(lift, () => lift.IsOpen);
        WalkTo(body, LiftProbeTarget(LiftCabinProbeZ));
        tour.FaceWorldPosition(station.position + Vector3.up * .46f);
        Check(lift.TrySelectFloor(floor == 1 ? 2 : 1), "select failed");
        lift.AdvanceLift(.07f);
        WalkTo(body, LiftProbeTarget(JEILiftController.LandingZ));
        lift.AdvanceLift(.05f);
        AdvanceLiftUntil(lift, () => lift.IsOpen);
        Check(!lift.PowerFailure, "doorway interlock failed");
        WalkTo(body, LiftProbeTarget(LiftCabinProbeZ));
        if (destination > 0) Check(lift.TrySelectFloor(destination), "destination rejected");
        else lift.AdvanceLift(2.55f);
        lift.AdvanceLift(.48f);
        Check(!lift.PowerFailure && !lift.IsMoving && lift.CabinPosition == dock, "early trigger");
        AdvanceLiftUntil(lift, () => lift.PowerFailure);
        Check(!lamp.enabled && body.enabled, "no blackout or passenger is frozen");
        VerifySealedLiftDoors(view, 0);
        lift.AdvanceLift(60);
        Check(!lift.TrySelectFloor(2) && !lift.TryCall() && lift.CabinPosition == dock, "moved during outage");
        yield return StoryDelay(.87);
        Check(lamp.enabled && lamp.color.r > lamp.color.g * 4, "emergency lighting");
        VerifyLabels(station);
        shot("Lift_Failure");
        yield return Press(Key.E);
        yield return StoryDelay(.25);
        RequireVisibleStoryText("RESTORE THE");
        var initial = new int[16];
        for (int i = 0; i < 16; i++) initial[i] = Ports(i);
        var answer = SolvePanel(initial);
        // A west-facing input rotates toward the top edge. Otherwise leave it disconnected.
        int spare = (initial[0] & 8) != 0 ? 0 : 3;
        Click("Conduit " + spare);
        yield return StoryDelay(.24);
        int moved = Ports(spare);
        Check(moved == (initial[spare] * 2 % 16) + initial[spare] / 8, "clockwise quarter turn");
        yield return Press(Key.Escape);
        yield return StoryDelay(.18);
        Check(!view.GetComponent<JEITourHUD>().IsMenuOpen && !GameObject.Find("Lift circuit") && lift.PowerFailure, "ESC conflict");
        shot("Lift_ClosedPanel");
        yield return Press(Key.Escape);
        yield return StoryDelay(.25);
        var menu = view.GetComponent<JEITourHUD>();
        Check(menu.IsMenuOpen && Time.timeScale == 0 && lift.PowerFailure, "pause during outage");
        yield return Press(Key.Escape);
        yield return StoryDelay(.25);
        Check(!menu.IsMenuOpen && Time.timeScale > 0 && lift.PowerFailure, "resume during outage");
        yield return Press(Key.E);
        yield return StoryDelay(.22);
        Check(Ports(spare) == moved, "lost rotation on reopen");
        Click("Reset circuit");
        for (int i = 0; i < 16; i++) Check(initial[i] == Ports(i), "reset changed the board");
        VerifyLabels(GameObject.Find("Lift circuit").transform);
        shot("Lift_Panel");
        yield return StoryDelay(.18);
        for (int i = 0; i < 16; i++)
            for (int turn = 0; turn < answer[i]; turn++) Click("Conduit " + i);
        yield return StoryDelay(.6);
        RequireVisibleStoryText("POWER RESTORED");
        VerifyLabels(station);
        VerifyLabels(GameObject.Find("Lift circuit").transform);
        shot("Lift_Restored");
        yield return Press(Key.Escape);
        yield return () => !lift.PowerFailure;
        Check(lamp.enabled && lamp.color == color && Mathf.Approximately(lamp.intensity, intensity), "wrong cabin light");
        Check(!GameObject.Find("Lift circuit"), "panel did not close");
        AdvanceLiftUntil(lift, () => lift.IsOpen);
        Check(lift.CurrentFloor == (destination == 0 ? floor : destination) && body.enabled, "ride not resumed");
        WalkTo(body, LiftProbeTarget(LiftCorridorProbeZ));
        AdvanceLiftUntil(lift, () => lift.IsClosed);
        if (destination == 0) PlaceStoryPlayer(tour, entry, facing);
    }
}