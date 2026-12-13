using UnityEngine;

// A sound is a sample of the player's position at emission time, never a tracking target.
internal sealed class JEIDeanSenses
{
    readonly JEITourController tour;
    readonly JEIDeanSettings cfg;
    readonly JEIOpeningDirector opening;
    readonly RaycastHit[] hits = new RaycastHit[24];
    float nextNoise;
    public JEIDeanSenses(JEITourController tour, JEIDeanSettings cfg, JEIOpeningDirector opening)
    {
        this.tour = tour;
        this.cfg = cfg;
        this.opening = opening;
    }
    public bool Clear(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        int count = Physics.RaycastNonAlloc(from, delta.normalized, hits, delta.magnitude,
            ~0, QueryTriggerInteraction.Ignore);
        if (count >= hits.Length) return false;
        for(int i=0;i<count;i++)
            if (!hits[i].transform.IsChildOf(tour.transform)) return false;
        return true;
    }
    public bool InView(Vector3 ground)
    {
        var cam = tour.view.GetComponent<Camera>();
        Vector3 v = cam.WorldToViewportPoint(ground + Vector3.up);
        if (v.z < 0 || v.x < -.1f || v.x > 1.1f || v.y < -.16f || v.y > 1.16f) return false;
        return Clear(tour.view.position,ground+Vector3.up*1.55f) || Clear(tour.view.position,ground+Vector3.up*.7f);
    }
    public bool Sees(JEIDeanActor actor, float distance, JEIDeanSettings.Route route)
    {
        Vector3 delta = tour.EyePosition - actor.Face;
        bool inCone = distance <= cfg.proximity || (distance <= route.sight &&
            Vector3.Angle(actor.Root.forward,delta) <= cfg.viewAngle*.5f);
        if (inCone && Clear(actor.Face,tour.EyePosition)) return true;
        var light=opening.Beam;
        if (!light || !light.isActiveAndEnabled || distance>cfg.flashlight) return false;
        Vector3 beam = actor.Face - light.transform.position;
        return beam.magnitude <= light.range && Vector3.Angle(beam,light.transform.forward) < light.innerSpotAngle*.5f
            && Clear(light.transform.position,actor.Face) && Clear(actor.Face,tour.EyePosition);
    }
    public bool Heard(JEIDeanSettings.Route route, float distance, float dt)
    {
        nextNoise -= dt;
        if (nextNoise > 0) return false;
        bool moving = tour.IsGrounded && tour.PlanarVelocity.sqrMagnitude > .09f;
        float range = moving ? (tour.IsRunning ? route.hearing : cfg.walkingSound) : 0;
        if (tour.Endurance.Fatigue > .2f) range = Mathf.Max(range,cfg.breathingSound);
        if (range < distance || range == 0) return false;
        nextNoise = moving ? (tour.IsRunning ? .3f : .52f) : .8f;
        return true;
    }
}
