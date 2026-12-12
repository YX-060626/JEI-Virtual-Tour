using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Common low-volume feedback for interactive UI controls.</summary>
internal sealed class JEIAudioUI : MonoBehaviour, IPointerEnterHandler, IPointerUpHandler
{
    static float nextHover;
    Selectable control;
    bool slider;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetHover() => nextHover = 0f;

    public static void Bind(Button button, bool click = true)
    {
        var feedback = button.gameObject.AddComponent<JEIAudioUI>();
        feedback.control = button;
        if (click) button.onClick.AddListener(() => JEIAudio.Play(JEISound.UIClick));
    }

    public static void Bind(Slider control)
    {
        var feedback = control.gameObject.AddComponent<JEIAudioUI>();
        feedback.control = control;
        feedback.slider = true;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!control || !control.IsInteractable() || Time.unscaledTime < nextHover) return;
        nextHover = Time.unscaledTime + .22f;
        JEIAudio.Play(JEISound.UIHover);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (slider && control.IsInteractable() && eventData.button == PointerEventData.InputButton.Left)
        {
            JEIAudio.Play(JEISound.UIClick);
            JEIAudio.Save();
        }
    }
}
