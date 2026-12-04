using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public static partial class JEIStructureBlockout
{
    static void VerifyWorldAudioRoutes(JEIStructureView view, JEITourController tour)
    {
        const float simulationStep = 1f / 60f;
        var audio = UnityEngine.Object.FindFirstObjectByType<JEIAudio>();
        RequireAfterHours(Application.isPlaying && audio, "World audio verification requires the running audio manager.");
        var controller = tour.GetComponent<CharacterController>();
        var floor = view.floors[0];
        Vector3 originalPosition = tour.transform.position;
        Quaternion originalRotation = tour.transform.rotation;
        CursorLockMode cursor = Cursor.lockState;
        var priorKeyboard = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>();

        AudioSource[] Voices(string name) => audio.GetComponentsInChildren<AudioSource>()
            .Where(source => source.isPlaying && source.clip && source.clip.name.StartsWith(name, StringComparison.Ordinal) &&
                Mathf.Approximately(source.spatialBlend, 1f) && source.outputAudioMixerGroup &&
                source.outputAudioMixerGroup.name == "SFX").ToArray();

        void ExpectCue(JEISound cue, int count = 1) => RequireAfterHours(Voices(cue.ToString()).Length == count,
            $"Expected {count} distinct spatial playback(s) for {cue}.");

        void ResetEffects()
        {
            foreach (var source in audio.GetComponentsInChildren<AudioSource>().Where(source => !source.loop &&
                source.outputAudioMixerGroup && source.outputAudioMixerGroup.name == "SFX"))
                source.Stop();
        }

        void PlaceOnCorridor()
        {
            var point = floor.TransformPoint(new Vector3(-8f, .06f, 4.60f));
            PlaceStoryPlayer(tour, point, point + Vector3.right + Vector3.up * 1.65f);
            for (int i = 0; i < 18; i++) tour.MoveCharacter(Vector2.zero, false, simulationStep);
            RequireAfterHours(tour.IsGrounded, "The footstep test corridor has no supporting floor.");
        }

        try
        {
            ResetEffects();
            PlaceOnCorridor();
            for (int i = 0; i < 64; i++) tour.MoveCharacter(Vector2.zero, false, simulationStep);
            RequireAfterHours(Voices("Footstep").Length == 0, "The stationary player emitted a footstep.");
            for (int i = 0; i < 110; i++) tour.MoveCharacter(Vector2.up, false, simulationStep);
            int walkSteps = Voices("Footstep").Length;
            RequireAfterHours(walkSteps > 0 && Voices("FootstepTile").Length == walkSteps,
                "The ground-floor corridor must use the dry indoor walking recording.");

            ResetEffects();
            PlaceOnCorridor();
            Cursor.lockState = CursorLockMode.Locked;
            PressTourKey(keyboard, Key.LeftShift, tour);
            RequireAfterHours(tour.IsRunning, "Run toggle was unavailable during the world audio check.");
            for (int i = 0; i < 110; i++) tour.MoveCharacter(Vector2.up, false, simulationStep);
            RequireAfterHours(Voices("FootstepTileRun").Length > walkSteps,
                "Running must use the running recordings at a higher step cadence.");
            PressTourKey(keyboard, Key.LeftShift, tour);

            ResetEffects();
            PlaceOnCorridor();
            tour.MoveCharacter(Vector2.zero, true, simulationStep);
            RequireAfterHours(!tour.IsGrounded, "The movement test never left the ground.");
            for (int i = 0; i < 10; i++) tour.MoveCharacter(Vector2.up, false, simulationStep);
            RequireAfterHours(!tour.IsGrounded && Voices("Footstep").Length == 0, "A footstep fired while airborne.");
            for (int i = 0; i < 90 && !tour.IsGrounded; i++) tour.MoveCharacter(Vector2.zero, false, simulationStep);
            RequireAfterHours(tour.IsGrounded, "The jump did not return to the same corridor.");
            ExpectCue(JEISound.Land);

            for (int level = 1; level < 4; level++)
                VerifySurface(view.floors[level].TransformPoint(new Vector3(-8f, .06f, 4.6f)), Vector3.right,
                    JEISound.FootstepTile, "Floor " + (level + 1) + " corridor");

            var lowerFlight = view.floors[3].Find("04_Stairs__to_floor_05");
            VerifyStairCue(lowerFlight, "Fourth-floor west stairs");
            var upperFlight = view.floors[4].Find("05_Stairs__to_floor_06/Sports hall to intermediate landing");
            VerifyStairCue(upperFlight, "Stairs above the fifth floor");
            var archiveFlight = view.floors[4].Find("05_Stairs__to_floor_06/Intermediate landing to rooftop");
            VerifyStairCue(archiveFlight, "East stairs to the archive", "STAIR_B__EAST");
            VerifySurface(view.floors[4].TransformPoint(new Vector3(0f, .06f, 0f)), Vector3.left,
                JEISound.FootstepConcrete, "Fifth-floor sports hall");
            VerifySurface(view.floors[5].TransformPoint(new Vector3(-8f, .06f, -4.6f)), Vector3.right,
                JEISound.FootstepWood, "Sixth-floor archive");
            VerifySurface(floor.TransformPoint(new Vector3(0f, -.24f, -23f)), Vector3.forward,
                JEISound.FootstepPaving, "Campus stone approach");
            VerifySurface(floor.TransformPoint(new Vector3(7f, -.24f, -22f)), Vector3.forward,
                JEISound.FootstepGrass, "Campus lawn");

            ResetEffects();
            var roomDoors = floor.GetComponentsInChildren<JEIRoomDoor>();
            var wood = roomDoors.First(leaf => leaf.transform.parent.name.StartsWith("N01 ", StringComparison.Ordinal));
            var glass = roomDoors.First(leaf => leaf.name.EndsWith("glass exit", StringComparison.Ordinal));
            VerifyDoorFoley(wood, JEISound.WoodDoorOpen, JEISound.WoodDoorClose);
            VerifyDoorFoley(glass, JEISound.GlassDoorOpen, JEISound.GlassDoorClose);
            ExpectCue(JEISound.DoorHandle, 4);
            ExpectCue(JEISound.WoodDoorOpen);
            ExpectCue(JEISound.WoodDoorClose);
            ExpectCue(JEISound.GlassDoorOpen);
            ExpectCue(JEISound.GlassDoorClose);

            ResetEffects();
            var lift = FindTourLift(view);
            PlaceProbe(controller, floor.TransformPoint(new Vector3(JEILiftController.ShaftX, .08f, LiftCorridorProbeZ)));
            RequireAfterHours(lift.TryCall(), "Calling the lift from its first-floor station failed during audio verification.");
            ExpectCue(JEISound.LiftButton);
            ExpectCue(JEISound.LiftDoorOpen);
            AdvanceLiftUntil(lift, () => lift.IsOpen);
            WalkTo(controller, LiftProbeTarget(LiftCabinProbeZ));
            RequireAfterHours(lift.TrySelectFloor(2), "Selecting a lift destination from inside the cabin failed.");
            ExpectCue(JEISound.LiftButton, 2);
            ExpectCue(JEISound.LiftDoorClose);
            AdvanceLiftUntil(lift, () => lift.IsMoving);
            var moving = Voices(nameof(JEISound.LiftMove));
            RequireAfterHours(moving.Length == 1 && moving[0].loop, "The moving lift has no single looping mechanical source.");
            AdvanceLiftUntil(lift, () => lift.IsOpen);
            RequireAfterHours(lift.CurrentFloor == 2, "The lift did not reach the selected floor.");
            ExpectCue(JEISound.LiftDing);
            ExpectCue(JEISound.LiftDoorOpen, 2);
            ExpectCue(JEISound.LiftMove, 0);

            ResetEffects();
            float delay = lift.AutoCloseDelay;
            lift.AdvanceLift(delay + .2f);
            RequireAfterHours(lift.IsOpen, "The door must remain open while the player is still in the lift.");
            WalkTo(controller, LiftProbeTarget(LiftCorridorProbeZ));
            lift.AdvanceLift(delay * .75f);
            RequireAfterHours(lift.IsOpen, "The lift closed before the exit delay elapsed.");
            WalkTo(controller, LiftProbeTarget(JEILiftController.LandingZ));
            lift.AdvanceLift(delay + .2f);
            RequireAfterHours(lift.IsOpen, "Standing in the doorway must hold the lift open.");

            WalkTo(controller, LiftProbeTarget(LiftCorridorProbeZ));
            lift.AdvanceLift(delay * .9f);
            RequireAfterHours(lift.IsOpen, "The doorway did not restart the exit delay.");
            lift.AdvanceLift(delay * .15f);
            ExpectCue(JEISound.LiftDoorClose);
            lift.AdvanceLift(.08f);
            Physics.SyncTransforms();
            WalkTo(controller, LiftProbeTarget(JEILiftController.LandingZ));
            AdvanceLiftUntil(lift, () => lift.IsOpen);
            ExpectCue(JEISound.LiftDoorOpen);
            RequireAfterHours(lift.CurrentFloor == 2, "The door interlock must keep the cabin at the current landing.");

            WalkTo(controller, LiftProbeTarget(LiftCorridorProbeZ));
            lift.AdvanceLift(delay + .1f);
            lift.AdvanceLift(.08f);
            RequireAfterHours(lift.TryCall(), "The call button must reopen an automatically closing door.");
            AdvanceLiftUntil(lift, () => lift.IsOpen);
            lift.AdvanceLift(delay + .1f);
            AdvanceLiftUntil(lift, () => lift.IsClosed);
            RequireAfterHours(lift.CurrentFloor == 2 && !lift.IsMoving, "Closing an empty lift must keep it parked.");
            VerifySealedLiftDoors(view, 0);
            ExpectCue(JEISound.LiftMove, 0);
            RequireAfterHours(lift.TryCall(), "The call button must reopen the parked lift after the doors close.");
            AdvanceLiftUntil(lift, () => lift.IsOpen);
            VerifySealedLiftDoors(view, 2);

            void VerifyStairCue(Transform flight, string area, string stair = "STAIR_A__WEST")
            {
                var tread = flight.Find(stair + "/Lower flight__riser_4").GetComponent<BoxCollider>();
                Vector3 step = tread.bounds.center;
                step.y = tread.bounds.max.y + .05f;
                VerifySurface(step, Vector3.forward, JEISound.FootstepStair, area);
            }

            void VerifySurface(Vector3 position, Vector3 direction, JEISound expected, string area)
            {
                ResetEffects();
                PlaceStoryPlayer(tour, position, position + direction + Vector3.up * 1.65f);
                for (int i = 0; i < 18; i++) tour.MoveCharacter(Vector2.zero, false, simulationStep);
                RequireAfterHours(tour.IsGrounded, area + " did not support the player.");
                for (int i = 0; i < 26; i++) tour.MoveCharacter(Vector2.up, false, simulationStep);
                int steps = Voices("Footstep").Length;
                RequireAfterHours(steps > 0 && Voices(expected.ToString()).Length == steps,
                    area + " did not play " + expected + ".");
            }

            void VerifyDoorFoley(JEIRoomDoor leaf, JEISound opens, JEISound closes)
            {
                RequireAfterHours(leaf.TryToggle(), "Could not open " + leaf.name);
                ExpectCue(opens, 0);
                FinishRoomDoorMotion(leaf, true);
                ExpectCue(opens);
                RequireAfterHours(leaf.TryToggle(), "Could not close " + leaf.name);
                leaf.AdvanceMotion(.05f);
                RequireAfterHours(leaf.IsMoving, "Closing door stopped before checking the latch.");
                ExpectCue(closes, 0);
                FinishRoomDoorMotion(leaf, false);
                ExpectCue(closes);
            }
        }
        finally
        {
            ResetEffects();
            InputSystem.RemoveDevice(keyboard);
            if (priorKeyboard != null) priorKeyboard.MakeCurrent();
            PlaceProbe(controller, originalPosition);
            tour.transform.rotation = originalRotation;
            Cursor.lockState = cursor;
            Physics.SyncTransforms();
        }
    }
}
