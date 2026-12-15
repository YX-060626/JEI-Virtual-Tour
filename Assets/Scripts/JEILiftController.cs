using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Calls, interlocks and drives the tour elevator without moving the rest of the building.</summary>
[DefaultExecutionOrder(35)]
public sealed class JEILiftController : MonoBehaviour
{
    public const float ShaftX = 10.9f;
    public const float LandingZ = 3.3f;
    public const float CabinFrontZ = 3.17f;
    public const float DoorWidth = 1.1f;
    public const float DoorHeight = 2.4f;

    [Serializable]
    public sealed class Landing
    {
        public Transform floor;
        public Transform leftDoor;
        public Transform rightDoor;
        public MeshRenderer button;
        public MeshRenderer indicator;
    }

    enum Phase { Closed, Opening, Open, Closing, PowerFailure, Moving }

    [SerializeField] JEIStructureView overview;
    [SerializeField] CharacterController player;
    [SerializeField] Transform cabin;
    [SerializeField] Transform cabinLeftDoor;
    [SerializeField] Transform cabinRightDoor;
    [SerializeField] Landing[] landings;
    [SerializeField] Material readyLamp;
    [SerializeField] Material standbyLamp;
    [SerializeField, Min(.1f)] float autoCloseDelay = 3f;

    const float DoorSpeed = 1.6f;
    const float DoorSlide = .565f;
    const float DoorOffset = .2775f;
    const float TravelSpeed = 1.8f;
    const float CabinSafeFrontZ = CabinFrontZ - .36f;
    Phase phase;
    int currentFloor = 1;
    int destinationFloor = 1;
    float openness;
    float doorwayClearTime;
    bool passengerBoarded;
    float travelElapsed;
    float travelDuration;
    float travelStart;
    float riderOffset;
    bool carryingPlayer;
    bool originalControllerState;
    MeshRenderer[] cabinRenderers;
    JEITourHUD tourHUD;
    Transform cabinAudioEmitter;
    JEILiftFault fault;
    bool closingOnBoarding;

    internal JEILiftFault AttachFault(JEIStoryGame story, JEIDeanDirector dean)
    {
        return fault ??= new JEILiftFault(story, dean, overview, tourHUD, cabin);
    }

    public int CurrentFloor => currentFloor;
    public int FloorCount => landings?.Length ?? 0;
    public bool IsOpen => phase == Phase.Open;
    public bool PowerFailure => phase == Phase.PowerFailure;
    public bool IsClosed => phase == Phase.Closed;
    public float AutoCloseDelay => Mathf.Max(.1f, autoCloseDelay);
    public bool IsMoving => phase == Phase.Moving;
    public Vector3 CabinPosition => cabin.position;

    public void Configure(JEIStructureView view, Transform car, Transform innerLeft, Transform innerRight,
        Landing[] stops, Material lit, Material dim)
    {
        overview = view;
        player = view.walkPlayer.GetComponent<CharacterController>();
        cabin = car;
        cabinLeftDoor = innerLeft;
        cabinRightDoor = innerRight;
        landings = stops;
        readyLamp = lit;
        standbyLamp = dim;
        PositionAtStop(1, false);
    }

    void Awake()
    {
        tourHUD = overview.GetComponent<JEITourHUD>();
        cabinRenderers = cabin.GetComponentsInChildren<MeshRenderer>(true);
        cabinAudioEmitter = cabin.Find("Cabin floor");
        PositionAtStop(1, false);
    }

    void Update()
    {
        if (phase == Phase.PowerFailure) return;
        if (overview.IsWalking && (!tourHUD || !tourHUD.BlocksTourInput) && Cursor.lockState == CursorLockMode.Locked)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.eKey.wasPressedThisFrame) TryCall();
                if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) TrySelectFloor(1);
                if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) TrySelectFloor(2);
                if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) TrySelectFloor(3);
                if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame) TrySelectFloor(4);
                if (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame) TrySelectFloor(5);
                if (keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame) TrySelectFloor(6);
            }
        }
        AdvanceLift(Time.deltaTime);
    }

    void LateUpdate()
    {
        int isolatedFloor = overview.SelectedFloor;
        bool visible = isolatedFloor == 0 || (!IsMoving && currentFloor == isolatedFloor);
        foreach (var renderer in cabinRenderers) renderer.enabled = visible;
        fault?.ShowDisplay(visible);
    }

    void OnDisable()
    {
        ToggleTravelSound(false);
        ReleaseRider();
    }

    public bool TryCall()
    {
        int landing = NearbyLanding();
        if (landing <= 0 || !RequestFloor(landing)) return false;
        if (Application.isPlaying) JEIAudio.PlayAt(JEISound.LiftButton, landings[landing - 1].button.transform.position);
        return true;
    }

    public bool TrySelectFloor(int floor)
    {
        if (!IsOpen || !IsInsideCabin() || !RequestFloor(floor)) return false;
        if (Application.isPlaying)
        {
            var button = cabin.Find("Floor selector/Floor " + floor + " button");
            JEIAudio.PlayAt(JEISound.LiftButton, button ? button.position : DoorAudioPosition(currentFloor));
        }
        return true;
    }

    bool RequestFloor(int floor)
    {
        if (floor < 1 || floor > landings.Length || phase is Phase.Moving or Phase.PowerFailure) return false;
        if (phase == Phase.Closing)
        {
            if (floor != currentFloor || destinationFloor != currentFloor) return false;
            OpenDoors();
            return true;
        }
        if (floor == currentFloor)
        {
            if (phase == Phase.Closed) OpenDoors();
            doorwayClearTime = 0f;
            return true;
        }
        if (phase == Phase.Opening || (phase == Phase.Open && DoorwayOccupied())) return false;

        destinationFloor = floor;
        if (phase == Phase.Open) CloseDoors();
        else StartTravel();
        return true;
    }

    // Uses the same stepping function in Play mode and deterministic scene verification.
    public void AdvanceLift(float elapsed)
    {
        if (elapsed <= 0f || phase == Phase.PowerFailure) return;
        if (fault != null && !fault.Consumed && phase != Phase.Moving)
        {
            if (fault.Hold && phase is Phase.Closing or Phase.Open) return;
            if (overview.IsWalking) fault.ObserveBoarding(IsInsideCabin(), DoorwayOccupied());
        }
        switch (phase)
        {
            case Phase.Opening:
                passengerBoarded |= IsInsideCabin();
                openness = Mathf.MoveTowards(openness, 1f, elapsed * DoorSpeed);
                if (openness >= 1f) phase = Phase.Open;
                SetDoorVisuals();
                break;
            case Phase.Open:
                bool insideCabin = IsInsideCabin();
                passengerBoarded |= insideCabin;
                if (insideCabin && fault != null && fault.ReadyToClose(elapsed))
                {
                    CloseDoors();
                    closingOnBoarding = true;
                    break;
                }
                if (insideCabin || DoorwayOccupied() || !player || !player.gameObject.activeInHierarchy)
                    doorwayClearTime = 0f;
                else if (passengerBoarded)
                {
                    doorwayClearTime += elapsed;
                    if (doorwayClearTime >= AutoCloseDelay) CloseDoors();
                }
                break;
            case Phase.Closing:
                bool closingAtStop = destinationFloor == currentFloor;
                if (DoorwayOccupied() || (closingAtStop && IsInsideCabin() &&
                    (!closingOnBoarding || !fault.CanFail)))
                {
                    destinationFloor = currentFloor;
                    OpenDoors();
                    return;
                }
                openness = Mathf.MoveTowards(openness, 0f, elapsed * DoorSpeed);
                SetDoorVisuals();
                if (openness <= 0f)
                {
                    // Both sets of leaves are physically closed. Do not start the motor or
                    // detach the controller until the repair has completed.
                    if ((closingOnBoarding || !closingAtStop) && IsInsideCabin() && fault?.CanFail == true)
                    {
                        closingOnBoarding = false;
                        phase = Phase.PowerFailure;
                        fault.Begin(ResumeAfterRepair);
                        return;
                    }
                    if (closingAtStop)
                    {
                        phase = Phase.Closed;
                        passengerBoarded = false;
                    }
                    else StartTravel();
                }
                break;
            case Phase.Moving:
                travelElapsed += elapsed;
                float progress = Mathf.Clamp01(travelElapsed / travelDuration);
                float y = Mathf.Lerp(travelStart, StopHeight(destinationFloor), Mathf.SmoothStep(0f, 1f, progress));
                SetCabinHeight(y);
                if (carryingPlayer)
                {
                    var position = transform.InverseTransformPoint(player.transform.position);
                    position.y = y + riderOffset;
                    player.transform.position = transform.TransformPoint(position);
                }
                if (progress < 1f) break;
                currentFloor = destinationFloor;
                ReleaseRider();
                ToggleTravelSound(false);
                PlayDoorCue(JEISound.LiftDing, currentFloor);
                OpenDoors();
                break;
        }
    }

    void ResumeAfterRepair()
    {
        if (phase != Phase.PowerFailure) return;
        if (destinationFloor == currentFloor) OpenDoors();
        else StartTravel(true);
    }

    void OpenDoors()
    {
        closingOnBoarding = false;
        doorwayClearTime = 0f;
        phase = Phase.Opening;
        SetDoorVisuals();
        if (openness < 1f) PlayDoorCue(JEISound.LiftDoorOpen, currentFloor);
    }

    void CloseDoors()
    {
        closingOnBoarding = false;
        doorwayClearTime = 0f;
        phase = Phase.Closing;
        PlayDoorCue(JEISound.LiftDoorClose, currentFloor);
    }

    void StartTravel(bool repairedRide = false)
    {
        // A passenger can stand flush against a closed door, outside the boarding margin.
        carryingPlayer = repairedRide || IsInsideCabin();
        passengerBoarded = carryingPlayer;
        if (carryingPlayer)
        {
            riderOffset = Mathf.Max(0f, transform.InverseTransformPoint(player.transform.position).y - cabin.localPosition.y);
            originalControllerState = player.enabled;
            player.enabled = false;
        }
        travelElapsed = 0f;
        travelStart = cabin.localPosition.y;
        travelDuration = 1f + Mathf.Abs(StopHeight(destinationFloor) - travelStart) / TravelSpeed;
        phase = Phase.Moving;
        SetDoorVisuals();
        ToggleTravelSound(true);
    }

    void ToggleTravelSound(bool play)
    {
        if (Application.isPlaying && cabinAudioEmitter)
            JEIAudio.SetSpatialLoop(JEISound.LiftMove, cabinAudioEmitter, play);
    }

    Vector3 DoorAudioPosition(int floor) =>
        transform.TransformPoint(new Vector3(ShaftX, StopHeight(floor) + 1.25f, LandingZ));

    void PlayDoorCue(JEISound cue, int floor)
    {
        if (Application.isPlaying) JEIAudio.PlayAt(cue, DoorAudioPosition(floor));
    }

    void ReleaseRider()
    {
        if (carryingPlayer && player) player.enabled = originalControllerState;
        carryingPlayer = false;
    }

    public void SetEditorLanding(int floor, bool open)
    {
        if (Application.isPlaying) throw new InvalidOperationException("Preview positions can only be applied in Edit mode.");
        PositionAtStop(floor, open);
    }

    void PositionAtStop(int floor, bool open)
    {
        currentFloor = destinationFloor = floor;
        phase = open ? Phase.Open : Phase.Closed;
        openness = open ? 1f : 0f;
        doorwayClearTime = 0f;
        passengerBoarded = false;
        SetCabinHeight(StopHeight(floor));
        SetDoorVisuals();
    }

    float StopHeight(int floor) => transform.InverseTransformPoint(landings[floor - 1].floor.position).y;

    void SetCabinHeight(float height)
    {
        var position = cabin.localPosition;
        position.y = height;
        cabin.localPosition = position;
    }

    void SetDoorVisuals()
    {
        float fraction = IsMoving ? 0f : Mathf.SmoothStep(0f, 1f, openness);
        SlideDoor(cabinLeftDoor, -1, fraction);
        SlideDoor(cabinRightDoor, 1, fraction);
        for (int i = 0; i < landings.Length; i++)
        {
            var landing = landings[i];
            bool docked = !IsMoving && currentFloor == i + 1;
            SlideDoor(landing.leftDoor, -1, docked ? fraction : 0f);
            SlideDoor(landing.rightDoor, 1, docked ? fraction : 0f);
            landing.indicator.sharedMaterial = docked ? readyLamp : standbyLamp;
            landing.button.sharedMaterial = destinationFloor == i + 1 ? readyLamp : standbyLamp;
        }
    }

    static void SlideDoor(Transform door, int direction, float fraction)
    {
        var position = door.localPosition;
        position.x = ShaftX + direction * (DoorOffset + DoorSlide * fraction);
        door.localPosition = position;
    }

    int NearbyLanding()
    {
        if (!player || !player.gameObject.activeInHierarchy) return 0;
        var p = transform.InverseTransformPoint(player.transform.position);
        if (Mathf.Abs(p.x - ShaftX) > 1.3f || p.z < 3.52f || p.z > 5.28f) return 0;
        for (int floor = 1; floor <= landings.Length; floor++)
            if (Mathf.Abs(p.y - StopHeight(floor)) < .55f) return floor;
        return 0;
    }

    bool IsInsideCabin()
    {
        if (!player || !player.gameObject.activeInHierarchy) return false;
        var p = transform.InverseTransformPoint(player.transform.position);
        return Mathf.Abs(p.y - cabin.localPosition.y) < 1f && Mathf.Abs(p.x - ShaftX) <= 1.04f &&
            p.z >= .53f && p.z <= CabinSafeFrontZ;
    }

    bool DoorwayOccupied()
    {
        if (!player || !player.gameObject.activeInHierarchy) return false;
        var p = transform.InverseTransformPoint(player.transform.position);
        return Mathf.Abs(p.y - StopHeight(currentFloor)) < 1.1f && Mathf.Abs(p.x - ShaftX) < 1.23f &&
            p.z > CabinSafeFrontZ && p.z < LandingZ + player.radius + .065f;
    }

    internal string InteractionPrompt()
    {
        if (phase == Phase.PowerFailure) return fault.Prompt;
        if (carryingPlayer) return $"Lift moving to floor {destinationFloor}";
        if (IsInsideCabin()) return $"Floor {currentFloor} · Press 1–{FloorCount} to select a floor";
        if ((phase == Phase.Open || phase == Phase.Opening || phase == Phase.Closing) && DoorwayOccupied())
            return "Step fully inside or return to the corridor";
        int landing = NearbyLanding();
        if (landing == 0) return null;
        if (phase == Phase.Closing && currentFloor == landing && destinationFloor == currentFloor)
            return "Doors closing · E to reopen";
        if (IsMoving || phase == Phase.Closing) return $"Lift moving to floor {destinationFloor}";
        if (currentFloor == landing && (phase == Phase.Open || phase == Phase.Opening))
            return $"Step inside · Press 1–{FloorCount}";
        return "E — Call lift / Open doors";
    }
}
