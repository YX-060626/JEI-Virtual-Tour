using UnityEngine;

/// <summary>A normally locked campus exit. Future game state may unlock and open it.</summary>
[DisallowMultipleComponent]
public sealed class JEICampusGate : MonoBehaviour
{
    [SerializeField] Transform leftLeaf;
    [SerializeField] Transform rightLeaf;
    [SerializeField] GameObject lockHardware;
    [SerializeField] bool locked = true;

    const float OpeningSeconds = 1.2f;
    bool opening;
    float progress;

    public bool IsLocked => locked;
    public bool IsOpen => progress >= 1f;

    public void Configure(Transform left, Transform right, GameObject padlock)
    {
        leftLeaf = left;
        rightLeaf = right;
        lockHardware = padlock;
        locked = true;
    }

    public void Unlock()
    {
        locked = false;
        if (lockHardware) lockHardware.SetActive(false);
    }

    public bool TryOpen()
    {
        if (locked || !leftLeaf || !rightLeaf) return false;

        opening = true;
        return true;
    }

    void Update()
    {
        if (!opening || IsOpen) return;

        progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / OpeningSeconds);
        float turn = 90f * Mathf.SmoothStep(0f, 1f, progress);
        // Both leaves swing toward the exterior, away from the arrival path.
        leftLeaf.localRotation = Quaternion.Euler(0f, turn, 0f);
        rightLeaf.localRotation = Quaternion.Euler(0f, -turn, 0f);
    }
}
