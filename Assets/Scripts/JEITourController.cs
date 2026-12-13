using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>One player and one camera shared by both walking perspectives.</summary>
[RequireComponent(typeof(CharacterController))]
public class JEITourController : MonoBehaviour
{
    static readonly Vector3 EyeOffset = new(0f, 1.65f, 0f);
    const float CameraRadius = .18f;
    const float CameraClearance = .06f;
    const float MinimumAvatarDistance = .65f;
    const float CameraExtendSpeed = 5f;

    public Transform view;
    public Transform avatar;
    public float speed = 3.2f;
    public float runSpeed = 5.8f;
    public float jumpHeight = .9f;
    public float gravity = 18f;
    internal JEIEndurance Endurance { get; set; }

    internal void ReturnToLanding(Vector3 point, Vector3 look)
    {
        controller.enabled = false;
        transform.position = point;
        controller.enabled = true;
        verticalSpeed = 0;
        PlanarVelocity = Vector3.zero;
        IsRunning = false;
        ignoreLookFrame = true;
        walkingAudio?.ResetMovement();
        FaceWorldPosition(look);
    }

    public bool IsRunning { get; private set; }
    public bool IsThirdPerson { get; private set; }
    public bool IsGrounded { get { return controller != null && controller.isGrounded; } }
    public float VerticalSpeed { get { return verticalSpeed; } }
    public Vector3 PlanarVelocity { get; private set; }
    public float mouseSensitivity = .12f;
    [SerializeField, Min(.75f)] float thirdPersonDistance = 2.6f;
    public Vector3 EyePosition => transform.TransformPoint(EyeOffset);
    public Quaternion AimRotation => transform.rotation * Quaternion.Euler(pitch, 0f, 0f);
    internal JEITourHUD Menu { get; set; }
    readonly RaycastHit[] cameraHits = new RaycastHit[16];
    Renderer[] avatarRenderers;
    JEIAvatarMotion avatarMotion;
    float pitch, verticalSpeed, followDistance;
    bool? avatarVisible;
    bool ignoreLookFrame;
    CharacterController controller;
    JEIWalkingAudio walkingAudio;
    float baseStepOffset;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        baseStepOffset = controller.stepOffset;
        avatarRenderers = avatar ? avatar.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
        avatarMotion = avatar ? avatar.GetComponent<JEIAvatarMotion>() : null;
        SetAvatarVisible(false);
        if (Application.isPlaying) walkingAudio = new JEIWalkingAudio(transform);
    }

    void OnEnable()
    {
        verticalSpeed = 0;
        ignoreLookFrame = true;
        walkingAudio?.ResetMovement();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        UpdateView(snap: true);
    }

    void OnDisable()
    {
        walkingAudio?.Suspend();
        SetAvatarVisible(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnApplicationFocus(bool focused) { ignoreLookFrame = true; }

    void Update()
    {
        if (!view || (Menu && Menu.BlocksTourInput)) return;
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            ignoreLookFrame = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        Vector2 input = Vector2.zero;
        bool jump = false;
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            if (mouse != null && !ignoreLookFrame)
            {
                Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(0, delta.x, 0);
                pitch = Mathf.Clamp(pitch - delta.y, -80f, 80f);
            }
            if (keyboard != null)
            {
                if (keyboard.vKey.wasPressedThisFrame) SetThirdPerson(!IsThirdPerson);
                if (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame)
                    IsRunning = !IsRunning && (Endurance == null || !Endurance.Winded);
                jump = keyboard.spaceKey.wasPressedThisFrame;
                input = Vector2.ClampMagnitude(new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                    (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0)), 1);
            }
        }
        MoveCharacter(input, jump, Time.deltaTime);
        ignoreLookFrame = false;
    }

    // Shared by normal input and deterministic collision verification in the editor.
    public void MoveCharacter(Vector2 input, bool jumpPressed, float deltaTime)
    {
        if (controller == null || !controller.enabled || deltaTime <= 0) return;
        input = Vector2.ClampMagnitude(input, 1);
        bool grounded = controller.isGrounded;
        if (grounded && verticalSpeed <= 0) verticalSpeed = -2;
        if (jumpPressed && grounded && verticalSpeed <= 0)
            verticalSpeed = Mathf.Sqrt(2 * gravity * jumpHeight);
        else verticalSpeed = Mathf.Max(verticalSpeed - gravity * deltaTime, -30);
        controller.stepOffset = grounded && verticalSpeed <= 0 ? baseStepOffset : 0;
        Vector3 before = transform.position;
        Vector3 movement = (transform.right * input.x + transform.forward * input.y) * (IsRunning ? runSpeed : speed);
        float impactVelocity = verticalSpeed;
        CollisionFlags hits = controller.Move((movement + Vector3.up * impactVelocity) * deltaTime);
        if ((hits & CollisionFlags.Above) != 0 && verticalSpeed > 0) verticalSpeed = 0;
        if ((hits & CollisionFlags.Below) != 0 && verticalSpeed < 0) verticalSpeed = -2;
        PlanarVelocity = Vector3.ProjectOnPlane((transform.position - before) / deltaTime, Vector3.up);
        if (Endurance != null && !(Menu && Menu.BlocksTourInput))
        {
            Endurance.Tick(IsRunning && input.sqrMagnitude > .001f && PlanarVelocity.sqrMagnitude > .04f, deltaTime);
            if (Endurance.Winded) IsRunning = false;
        }
        walkingAudio?.AdvanceSteps(IsRunning, controller.isGrounded, impactVelocity,
            input.sqrMagnitude > .001f ? PlanarVelocity.magnitude * deltaTime : 0f, deltaTime);
    }

    void LateUpdate()
    {
        if (IsThirdPerson && avatarMotion)
            avatarMotion.Animate(PlanarVelocity, IsRunning, IsGrounded, verticalSpeed, Time.deltaTime);
        UpdateView(snap: false);
        if (view) walkingAudio?.UpdateEnvironment(view.position);
    }

    public void SetThirdPerson(bool enabled)
    {
        IsThirdPerson = enabled;
        UpdateView(snap: true);
    }

    public void FaceWorldPosition(Vector3 point)
    {
        Vector3 direction = point - EyePosition;
        Vector3 horizontal = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (horizontal.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(horizontal);
        pitch = Mathf.Clamp(Mathf.Atan2(-direction.y, horizontal.magnitude) * Mathf.Rad2Deg, -80f, 80f);
        UpdateView(snap: true);
    }

    void UpdateView(bool snap)
    {
        if (!view) return;
        Quaternion rotation = AimRotation;
        Vector3 eye = EyePosition + Vector3.up * (Endurance?.Bob ?? 0f);
        if (!IsThirdPerson)
        {
            view.SetPositionAndRotation(eye, rotation);
            SetAvatarVisible(false);
            return;
        }

        Vector3 behind = rotation * Vector3.back;
        float available = ResolveCameraDistance(eye, behind);
        // Pull in immediately at obstacles and ease out once there is room again.
        followDistance = snap || available < followDistance
            ? available
            : Mathf.MoveTowards(followDistance, available, CameraExtendSpeed * Time.deltaTime);
        view.SetPositionAndRotation(eye + behind * followDistance, rotation);
        SetAvatarVisible(followDistance > MinimumAvatarDistance);
    }

    float ResolveCameraDistance(Vector3 eye, Vector3 direction)
    {
        float available = thirdPersonDistance;
        RaycastHit[] hits = cameraHits;
        int count = Physics.SphereCastNonAlloc(eye, CameraRadius, direction, hits, thirdPersonDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
        {
            hits = Physics.SphereCastAll(eye, CameraRadius, direction, thirdPersonDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(transform)) continue;
            available = Mathf.Min(available, Mathf.Max(0f, hits[i].distance - CameraClearance));
        }
        return available;
    }

    void SetAvatarVisible(bool visible)
    {
        if (avatarRenderers == null || avatarVisible == visible) return;
        foreach (var renderer in avatarRenderers)
            if (renderer) renderer.enabled = visible;
        avatarVisible = visible;
    }
}
