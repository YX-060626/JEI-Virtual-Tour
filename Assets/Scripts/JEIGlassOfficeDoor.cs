using UnityEngine;

/// <summary>The automatic glass door in 1-005 swings away from the approaching player.</summary>
public sealed class JEIGlassOfficeDoor : MonoBehaviour
{
    [SerializeField] Vector3 closedLocalEuler = Vector3.zero;
    [SerializeField] Vector3 openLocalEuler = new Vector3(0, -90, 0);
    [SerializeField] float openingDistance = 2f;
    [SerializeField] float closingDistance = 2.5f;
    [SerializeField] float degreesPerSecond = 140f;

    JEITourController player;
    bool wantsOpen;
    Quaternion swingTarget;
    float openingSpeed;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        wantsOpen = false;
        swingTarget = Quaternion.Euler(openLocalEuler);
        openingSpeed = degreesPerSecond;
        SetOpenImmediate(false);
    }

    void Update()
    {
        if (!Application.isPlaying || Time.deltaTime <= 0f) return;
        if (!player) player = FindFirstObjectByType<JEITourController>(FindObjectsInactive.Include);
        AdvanceDoor(Time.deltaTime);
    }

    void AdvanceDoor(float deltaTime)
    {
        bool wasOpen = wantsOpen;
        Quaternion closed = Quaternion.Euler(closedLocalEuler);
        bool onFloor = player && player.isActiveAndEnabled &&
            Mathf.Abs(player.transform.position.y - transform.position.y) <= 2.2f;
        if (!onFloor) wantsOpen = false;
        else
        {
            // The 1.16 m leaf extends along local +Z. Measure in the stationary
            // closed frame so the moving leaf cannot change the approach side.
            Quaternion frame = transform.parent ? transform.parent.rotation * closed : closed;
            Vector3 offset = Quaternion.Inverse(frame) * (player.transform.position - transform.position);
            offset.y = 0f;
            offset.z -= .58f;
            if (!wantsOpen && offset.sqrMagnitude < openingDistance * openingDistance)
            {
                // Latch until fully closed, including when a closing door reopens.
                if (Quaternion.Angle(transform.localRotation, closed) <= .01f)
                {
                    float swing = Mathf.Abs(Mathf.DeltaAngle(closedLocalEuler.y, openLocalEuler.y));
                    swingTarget = closed * Quaternion.AngleAxis(offset.x < 0f ? swing : -swing, Vector3.up);

                    // Match a fast approach so the edge clears the runner's path.
                    float approach = -Mathf.Sign(offset.x) * Vector3.Dot(player.PlanarVelocity, frame * Vector3.right);
                    openingSpeed = Mathf.Max(degreesPerSecond, swing * approach / Mathf.Max(.1f, openingDistance));
                }
                wantsOpen = true;
            }
            else if (offset.sqrMagnitude > closingDistance * closingDistance) wantsOpen = false;
        }

        Quaternion target = wantsOpen ? swingTarget : closed;
        bool moving = Quaternion.Angle(transform.localRotation, target) > .01f;
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target,
            (wantsOpen ? openingSpeed : degreesPerSecond) * deltaTime);
        if (!moving || !onFloor) return;
        if ((!wasOpen && wantsOpen) || (!wantsOpen && Quaternion.Angle(transform.localRotation, target) <= .01f))
            JEIAudio.PlayAt(wantsOpen ? JEISound.GlassDoorOpen : JEISound.GlassDoorClose,
                transform.position + Vector3.up * 1.05f);
    }

    /// <summary>
    /// Allows an editor geometry probe to move the assembled leaf without
    /// changing the saved default, runtime proximity state, or door settings.
    /// </summary>
    public void SetOpenImmediate(bool open)
    {
        transform.localRotation = Quaternion.Euler(open ? openLocalEuler : closedLocalEuler);
    }
}
