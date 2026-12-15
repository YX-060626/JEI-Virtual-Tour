using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Routes the walking player's F key to one nearby room door.</summary>
[RequireComponent(typeof(JEITourController))]
[DefaultExecutionOrder(50)]
public sealed class JEIRoomInteraction : MonoBehaviour
{
    JEITourController tour;
    float blockedUntil;

    public JEIRoomDoor Target { get; private set; }

    void Awake() => tour = GetComponent<JEITourController>();
    void OnDisable() => Target = null;

    void LateUpdate() => ReadDoorInput();

    void ReadDoorInput()
    {
        if (!tour.isActiveAndEnabled || (tour.Menu && tour.Menu.BlocksTourInput) || Cursor.lockState != CursorLockMode.Locked)
        {
            Target = null;
            return;
        }

        var next = JEIRoomDoor.FindLookTarget(tour);
        if (next != Target) blockedUntil = 0f;
        Target = next;
        if (Target && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            blockedUntil = Target.TryToggle() ? 0f : Time.unscaledTime + 1.1f;
    }

    internal string InteractionPrompt()
    {
        if (!Target || Cursor.lockState != CursorLockMode.Locked) return null;
        if (Target.Locked) return Time.unscaledTime < blockedUntil ? "Locked" : "F — Check locked door";
        return Time.unscaledTime < blockedUntil ? "Door blocked" :
            Target.IsBlocked ? "Door blocked · F to reverse" : Target.TargetOpen ? "F — Close door" : "F — Open door";
    }
}
