using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal sealed class JEIDeanActor
{
    readonly JEIDeanSettings settings;
    readonly Transform[] legs = new Transform[2], arms = new Transform[2];
    readonly Transform head;
    readonly Material eyes;
    readonly Light[] spill = new Light[2];
    readonly Transform[] shoes = new Transform[2];
    Transform friendlyHead;
    float nod;
    readonly Volume volume;
    readonly VolumeProfile profile;
    readonly UniversalAdditionalCameraData camera;
    readonly bool originalPost;
    readonly Transform body;
    GameObject model;
    Vector3 previous;
    float phase, time, amplitude, yaw;
    public readonly Transform Root;
    public bool Friendly { get; private set; }
    public float Intensity { get; private set; }
    public Vector3 Face => Root.position + Vector3.up*1.56f;
    public JEIDeanActor(JEIDeanSettings config, Transform owner, Camera walking)
    {
        settings = config;
        Root = new GameObject("Dean Gao").transform;
        Root.SetParent(owner, false);
        Root.gameObject.SetActive(false);
        model = Object.Instantiate(config.serious,Root,false);
        body = model.transform;
        head = body.Find("Head");
        eyes = new Material(config.redEyes);
        eyes.EnableKeyword("_EMISSION");
        foreach(var part in head.GetComponentsInChildren<Renderer>(true))
        {
            if (part.name == "Eye catchlight") part.sharedMaterial = eyes;
            if (part.name != "Eye") continue;
            var slots = part.sharedMaterials;
            for (int i=0; i<slots.Length; i++)
                if (slots[i] && slots[i].name.Contains("Brown_Iris")) slots[i] = eyes;
            part.sharedMaterials = slots;
        }
        // Restrict reflected colour to the eyelids. These lights have no shadows or reach into the room.
        for (int i=0; i<2; i++)
        {
            var fill = spill[i] = new GameObject("Iris spill").AddComponent<Light>();
            fill.transform.SetParent(head,false);
            fill.transform.localPosition = new Vector3(i==0 ? -.049f : .049f,.026f,.119f);
            fill.type = LightType.Point;
            fill.color = new Color(1,.01f,.004f);
            fill.shadows = LightShadows.None;
            fill.range = .055f;
            fill.intensity = 0;
        }
        for (int i=0;i<2;i++)
        {
            string side = i==0 ? "Left " : "Right ";
            float sign = i==0 ? -1 : 1;
            legs[i]=Pivot(side,new Vector3(.103f*sign,.84f,0),"straight-cut trouser leg");
            shoes[i]=Pivot(side,new Vector3(.103f*sign,.095f,0),"everyday shoe","shoe outsole");
            shoes[i].SetParent(legs[i],true);
            arms[i]=Pivot(side,new Vector3(.216f*sign,1.32f,0),"arm","hand","short sleeve","sleeve binding");
        }
        camera = walking.GetUniversalAdditionalCameraData();
        originalPost = camera.renderPostProcessing;
        volume = Root.gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 40;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var bloom = profile.Add<Bloom>();
        bloom.intensity.Override(config.bloom);
        bloom.threshold.Override(1.16f);
        bloom.scatter.Override(.45f);
        volume.sharedProfile = profile;
    }
    Transform Pivot(string side, Vector3 center, params string[] parts)
    {
        Transform joint = new GameObject(side + parts[0] + " pivot").transform;
        joint.SetParent(body,false);
        joint.localPosition = center;
        foreach(string part in parts)
        {
            var mesh = body.Find(side + part);
            if (mesh) mesh.SetParent(joint,true);
        }
        return joint;
    }
    public void LightOnFloor(int floor)
    {
        // Match JEIRestoredLighting's per-storey rendering layers, retaining the flashlight layer.
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            r.renderingLayerMask = 1u | (1u << floor);
    }
    public void Enable(bool visible)
    {
        Root.gameObject.SetActive(visible);
        bool glow = visible && !Friendly;
        volume.enabled = glow;
        if (camera) camera.renderPostProcessing = glow || originalPost;
        previous = Root.position;
        yaw = Root.eulerAngles.y;
    }
    public void Position(Vector3 point, Vector3 facing)
    {
        Root.SetPositionAndRotation(point,Quaternion.LookRotation(facing));
        Enable(true);
    }
    public void TurnFriendly()
    {
        if (Friendly) return;
        Friendly = true;
        model.SetActive(false);
        Object.Destroy(model);
        model = Object.Instantiate(settings.friendly,Root,false);
        friendlyHead=model.transform.Find("Head");
        friendlyHead.localRotation=head.localRotation;
        nod=1;
        LightOnFloor(6);
        Intensity = 0;
        Enable(true);
    }
    public void Animate(float dt, bool alert, float redemption = 0)
    {
        time += dt;
        if (Friendly)
        {
            nod=Mathf.MoveTowards(nod,0,dt*1.4f);
            friendlyHead.localRotation = Quaternion.Euler(nod*12+1.4f*Mathf.Sin(time*2),0,0);
            return;
        }
        Intensity = (alert ? settings.bright : settings.dim*(1+.28f*Mathf.Sin(time*3))) * (1-redemption);
        foreach (var fill in spill) fill.intensity=Intensity*.000007f;
        eyes.SetColor("_EmissionColor",new Color(1,.003f,.001f)*Intensity);
        eyes.SetColor("_BaseColor", Color.Lerp(new Color(.58f,.015f,.01f), new Color(.15f,.07f,.025f), redemption));
        float distance = Vector3.Distance(Root.position,previous);
        float angle = Mathf.DeltaAngle(yaw,Root.eulerAngles.y);
        yaw = Root.eulerAngles.y;
        previous = Root.position;
        float speed = distance / Mathf.Max(.001f,dt);
        float run = Mathf.InverseLerp(2.5f,5,speed);
        phase += (distance + Mathf.Abs(angle)*.002f) * Mathf.PI / Mathf.Lerp(.67f,1.18f,run);
        amplitude = Mathf.MoveTowards(amplitude,Mathf.Clamp01(speed*.52f + Mathf.Abs(angle)*.018f),dt*8);
        float swing = Mathf.Sin(phase)*amplitude;
        float arc = Mathf.Lerp(21,31,run);
        for(int i=0;i<2;i++)
        {
            float step = swing*(i==0 ? 1 : -1);
            legs[i].localRotation = Quaternion.Euler(step*arc,0,0);
            float lift=Mathf.Max(0,Mathf.Cos(phase)*(i==0 ? -1 : 1))*amplitude;
            legs[i].localScale=new Vector3(1,1-lift*Mathf.Lerp(.05f,.115f,run),1);
            shoes[i].localRotation=Quaternion.Euler(-step*arc+lift*12,0,0);
            arms[i].localRotation = Quaternion.Euler(-step*arc*.8f,0,0);
        }
        body.localPosition = Vector3.down*(.84f*(1-Mathf.Cos(arc*swing*Mathf.Deg2Rad)));
        head.localRotation = Quaternion.Euler(redemption*12+1.6f*Mathf.Sin(time*2.1f), Mathf.Clamp(angle*1.5f,-12,12),0);
    }
    public void Dispose()
    {
        if(camera) camera.renderPostProcessing=originalPost;
        Object.Destroy(eyes);
        foreach(var effect in profile.components) Object.Destroy(effect);
        Object.Destroy(profile);
    }
}
