using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>First-person controls for the walking tour.</summary>
[RequireComponent(typeof(CharacterController))]
public class JEITourController : MonoBehaviour
{
    static readonly Vector3 EyeOffset = new(0f, 1.65f, 0f);

    public Transform view;
    public Transform avatar;
    public float speed = 3.2f;
    public float runSpeed = 5.8f;
    public float jumpHeight = .9f;
    public float gravity = 18f;
    public bool IsRunning { get; private set; }
    public bool IsGrounded { get { return controller != null && controller.isGrounded; } }
    public float VerticalSpeed { get { return verticalSpeed; } }
    public Vector3 PlanarVelocity { get; private set; }
    public float mouseSensitivity = .12f;
    public Vector3 EyePosition => transform.TransformPoint(EyeOffset);
    internal JEITourHUD Menu { get; set; }
    float pitch, verticalSpeed;
    bool ignoreLookFrame;
    CharacterController controller;
    JEIWalkingAudio walkingAudio;
    float baseStepOffset;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        baseStepOffset = controller.stepOffset;
        if (avatar)
            foreach (var renderer in avatar.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
        if (Application.isPlaying) walkingAudio = new JEIWalkingAudio(transform);
    }

    void OnEnable()
    {
        verticalSpeed = 0;
        ignoreLookFrame = true;
        walkingAudio?.ResetMovement();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        UpdateView();
    }

    void OnDisable()
    {
        walkingAudio?.Suspend();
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
                if (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame)
                    IsRunning = !IsRunning;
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
        walkingAudio?.AdvanceSteps(IsRunning, controller.isGrounded, impactVelocity,
            input.sqrMagnitude > .001f ? PlanarVelocity.magnitude * deltaTime : 0f, deltaTime);
    }

    void LateUpdate()
    {
        UpdateView();
        if (view) walkingAudio?.UpdateEnvironment(view.position);
    }

    public void FaceWorldPosition(Vector3 point)
    {
        Vector3 direction = point - EyePosition;
        Vector3 horizontal = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (horizontal.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(horizontal);
        pitch = Mathf.Clamp(Mathf.Atan2(-direction.y, horizontal.magnitude) * Mathf.Rad2Deg, -80f, 80f);
        UpdateView();
    }

    void UpdateView()
    {
        if (!view) return;
        Quaternion rotation = transform.rotation * Quaternion.Euler(pitch, 0, 0);
        view.SetPositionAndRotation(EyePosition, rotation);
    }
}
