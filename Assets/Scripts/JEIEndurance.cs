using UnityEngine;

public sealed class JEIEndurance
{
    readonly JEIDeanSettings settings;
    float rest, phase;
    public float Value { get; private set; }
    public bool Winded { get; private set; }
    public float Fatigue { get; private set; }
    public float Ratio => Mathf.Clamp01(Value / settings.capacity);
    public float Rhythm => Mathf.Sin(phase);
    public float Bob => settings.breathBob * Fatigue * Rhythm;
    public JEIEndurance(JEIDeanSettings settings)
    {
        this.settings = settings;
        Reset();
    }
    public void Reset()
    {
        Value = settings.capacity;
        Winded = false;
        rest = Fatigue = phase = 0;
    }
    public void Tick(bool sprinting, float dt)
    {
        if (sprinting && !Winded)
        {
            Value -= settings.drain * dt;
            rest = settings.recoverDelay;
            if (Value <= .001f) { Value = 0; Winded = true; }
        }
        else
        {
            float delay = Mathf.Min(rest, dt);
            rest -= delay;
            Value = Mathf.Min(settings.capacity, Value + (dt - delay) * settings.recovery);
            if (Value >= settings.unlock) Winded = false;
        }
        Fatigue = Mathf.MoveTowards(Fatigue, Winded ? 1 : 0, dt * (Winded ? 4 : 1.6f));
        phase = Mathf.Repeat(phase + dt * Mathf.Lerp(5.2f, 1.8f, Ratio), Mathf.PI * 2);
    }
}
