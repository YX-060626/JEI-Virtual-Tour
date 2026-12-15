using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

/// <summary>One instance per story. The office door and the archive door have separate latches.</summary>
internal sealed class JEIOfficeTrial
{
    enum Phase { FindArchive, FindKey, Closing, Trapped, LeaveOffice, Escaped }
    Phase phase;
    readonly JEIStoryGame story;
    readonly JEITourController player;
    readonly Transform level;
    readonly JEIRoomDoor office, archive;
    readonly JEITrialPanel panel;
    readonly Transform key, note, lockFace;
    readonly List<Material> finishes = new();
    readonly Material brass, black, paper, luminous;
    bool read, wasThirdPerson, latched;
    Renderer originalPlaque;
    Transform doorSign, deskSign;
    bool floorVisible = true;
    float elapsed;
    Vector3 initialAim;
    public bool Busy => phase == Phase.Closing || panel.Visible;
    public bool Isolated => phase is Phase.Closing or Phase.Trapped or Phase.LeaveOffice;
    public bool RecoveredKey => phase == Phase.Escaped;
    public bool Staging => phase == Phase.Closing;
    public Vector3 Speaker => office.transform.TransformPoint(0,.025f,-.72f);

    public JEIOfficeTrial(JEIStoryGame game, JEIStructureView view, JEITourHUD menu)
    {
        story=game;
        level=view.floors[2];
        player=view.walkPlayer.GetComponent<JEITourController>();
        var entrances=level.Find("10_Room_Openings");
        office=Find(entrances,"03-N04 ").GetComponentInChildren<JEIRoomDoor>(true);
        archive=Find(entrances,"03-S01 ").GetComponentInChildren<JEIRoomDoor>(true);
        Transform room=Find(level.Find("06_Furnished_Rooms"),"03-N04__");
        brass=Finish("Aged brass",new Color32(191,135,66,255),.58f);
        black=Finish("Ebonised oak",new Color32(46,30,24,255),.09f);
        paper=Finish("Manila",new Color32(234,213,169,255),0,.25f);
        luminous=Finish("Key enamel",new Color32(255,188,72,255),.32f,1.38f);
        key=MakeKey(room.Find("Office computer workstation"));
        note=MakeLetter(room.Find("Walnut reception table"));
        lockFace=MountLock(office.Leaf);
        Signage(level.Find("07_Room_Number_Plaques"));
        panel=new JEITrialPanel(menu.Interface,menu.DisplayFont,lockFace,story.CloseModal,Release);
        archive.Lock(RequireKey);
        Sync();
    }

    static Transform Find(Transform parent,string prefix)
    {
        foreach(Transform child in parent)
            if(child.name.StartsWith(prefix,StringComparison.Ordinal)) return child;
        throw new InvalidOperationException("Office trial is missing "+prefix+" in "+parent.name);
    }

    bool Available => story.Progress.IsAvailable(3);
    public void Sync()
    {
        if(story.Progress.CurrentChapter==JEIArchiveProgress.Chapter.Completed && phase!=Phase.Escaped)
        {
            phase=Phase.Escaped;
            office.Unlock();
            archive.Unlock();
        }
        key.gameObject.SetActive(floorVisible && Available && phase < Phase.Closing);
        note.gameObject.SetActive(floorVisible && Isolated);
        lockFace.gameObject.SetActive(floorVisible && (latched || RecoveredKey));
    }

    // Story props are created after the overview caches the building renderers.
    // Follow the original plaque when Tab isolates a different floor.
    public void SyncVisibility(bool walking)
    {
        bool visible = walking || originalPlaque.enabled;
        if (visible == floorVisible) return;
        floorVisible = visible;
        deskSign.gameObject.SetActive(visible);
        doorSign.gameObject.SetActive(visible);
        Sync();
    }
    void Change(Phase next)
    {
        phase=next;
        story.RefreshProgress();
    }
    void RequireKey()
    {
        JEIAudio.PlayAt(JEISound.LatchRefused,archive.InteractionPoint);
        if (!Available) { story.Notice("Finish Chapter I first.\nThe key is in Dean Gao’s office (3-004)."); return; }
        if (phase==Phase.FindArchive) Change(Phase.FindKey);
        story.Notice("Room 3-006 is locked.\nFind the key in Dean Gao’s office (3-004).");
    }
    public Vector3 Objective(Vector3 stack) => phase switch
    {
        Phase.FindArchive => archive.InteractionPoint,
        Phase.FindKey => key.position,
        Phase.Closing or Phase.Trapped when !read => note.position,
        Phase.Trapped => lockFace.position,
        Phase.LeaveOffice => office.InteractionPoint,
        _ => stack
    };
    public bool ShowObjective(JEIStoryMap map)
    {
        switch(phase)
        {
            case Phase.FindKey: map.PresentObjective(30,"Find the key to Room 3-006","Dean Gao’s office  ·  3-004"); break;
            case Phase.Closing:
            case Phase.Trapped:
                if (read) map.PresentObjective(32,"Solve the ring lock","Inside the door  ·  3-004");
                else map.PresentObjective(31,"Read the note on the table","Dean Gao’s office  ·  3-004");
                break;
            case Phase.LeaveOffice: map.PresentObjective(33,"Escape from Room 3-004","Open the door and step outside"); break;
            default: return false;
        }
        return true;
    }

    bool LookingAt(Transform prop)
    {
        Vector3 delta=prop.position-player.EyePosition;
        float distance=delta.magnitude;
        return distance<2.45f && Vector3.Dot(player.view.forward,delta.normalized)>.87f &&
            story.HasClearInteractionPath(player.EyePosition,delta,distance,prop);
    }

    public string Prompt()
    {
        if (!Available || RecoveredKey) return null;
        if (phase==Phase.Trapped)
        {
            if (LookingAt(note)) return "E — Read the note";
            if (LookingAt(lockFace) || JEIRoomDoor.FindLookTarget(player)==office) return "E — Examine the ring lock";
        }
        else if (phase<Phase.Closing && LookingAt(key)) return "E — Take the key to 3-006";
        return null;
    }

    public void Interact()
    {
        if (!Available || Busy || RecoveredKey) return;
        if (phase==Phase.Trapped)
        {
            bool letter=LookingAt(note);
            if(!letter && !LookingAt(lockFace) && JEIRoomDoor.FindLookTarget(player)!=office) return;
            if (letter) { read=true; story.RefreshProgress(); }
            story.OpenModal();
            panel.Open(letter);
        }
        else if (phase<Phase.Closing && LookingAt(key))
        {
            JEIAudio.Play(JEISound.KeyTaken);
            initialAim=player.AimRotation * Vector3.forward;
            wasThirdPerson=player.IsThirdPerson;
            player.SetThirdPerson(false);
            elapsed=0;
            Change(Phase.Closing);
            // Install the latch before any other script can read F this frame.
            office.Lock(()=>story.Notice("The door is locked. Use E to examine the rings."),true);
            story.BeginOfficeScene();
        }
    }

    public void Tick()
    {
        if (panel.Visible) { panel.Tick(Keyboard.current?.escapeKey.wasPressedThisFrame==true); return; }
        if (phase==Phase.Closing)
        {
            elapsed+=Time.deltaTime;
            Vector3 aim=(Speaker+Vector3.up*1.56f-player.EyePosition).normalized;
            player.FaceWorldPosition(player.EyePosition+Vector3.Slerp(initialAim,aim,Mathf.SmoothStep(0,1,elapsed/.65f)));
            if (elapsed>.94f && office.TargetOpen) office.CloseForStory();
            // The desk is outside the swing arc. Only settle a stalled cinematic
            // door once its arc is clear of the player, never during normal interaction.
            if (elapsed>2.6f && office.IsBlocked &&
                office.transform.InverseTransformPoint(player.transform.position).z>2f)
                office.SetOpenImmediate(false);
            if (!latched && elapsed >= 1.85f && !office.TargetOpen && !office.IsMoving)
            {
                latched = true;
                JEIAudio.PlayAt(JEISound.RingClick, office.InteractionPoint);
                Sync();
            }
            if (elapsed < 3.25f || !latched) return;
            player.SetThirdPerson(wasThirdPerson);
            Change(Phase.Trapped);
            story.CloseModal();
            story.Notice("Dean Gao has locked the door.\nLook for a note on the table.");
        }
        // Cross the actual threshold. Finishing the puzzle alone does not resume the chase.
        if (phase==Phase.LeaveOffice && office.transform.InverseTransformPoint(player.transform.position).z<-.17f)
        {
            archive.Unlock();
            Change(Phase.Escaped);
            story.Notice("Key acquired  ·  Room 3-006");
        }
    }
    void Release()
    {
        office.Unlock();
        Change(Phase.LeaveOffice);
        story.Notice("Escape from Room 3-004");
    }

    Material Finish(string name,Color tint,float metallic,float glow=0)
    {
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=name};
        mat.SetColor("_BaseColor",tint);
        mat.SetFloat("_Metallic",metallic);
        mat.SetFloat("_Smoothness",.35f);
        if(glow>0) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor",tint.linear*glow); }
        finishes.Add(mat);
        return mat;
    }

    static Transform Group(Transform parent,string name,Vector3 pos)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=pos;
        return t;
    }
    static Transform Part(Transform parent,string name,Vector3 pos,Vector3 size,Material finish,bool round=false)
    {
        var go=GameObject.CreatePrimitive(round?PrimitiveType.Cylinder:PrimitiveType.Cube);
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=pos;
        go.transform.localScale=size;
        var collider=go.GetComponent<Collider>();
        collider.enabled=false;
        Object.Destroy(collider);
        var renderer=go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=finish;
        renderer.renderingLayerMask=1u|(1u<<3);
        return go.transform;
    }
    static void Print(Transform parent,string text,Vector3 pos,Vector3 euler,float width,float height)
    {
        var label=new GameObject("Engraving",typeof(TextMeshPro)).GetComponent<TextMeshPro>();
        label.transform.SetParent(parent,false);
        label.transform.localPosition=pos;
        label.transform.localRotation=Quaternion.Euler(euler);
        label.font=JEICinematicUI.Font;
        label.text=text;
        label.color=new Color32(242,212,157,255);
        label.alignment=TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta=new Vector2(width,height);
        label.enableAutoSizing=true;
        label.fontSizeMin=.045f;
        label.fontSizeMax=1.25f;
        label.textWrappingMode=TextWrappingModes.NoWrap;
    }
    void Signage(Transform plaques)
    {
        var original=Find(plaques,"3-004__");
        originalPlaque = original.GetComponent<Renderer>();
        originalPlaque.forceRenderingOff = true;
        var sign=Group(original,"Dean Gao’s office",new Vector3(0,0,-.07f));
        doorSign = sign;
        Part(sign,"Walnut",Vector3.zero,new Vector3(.59f,.27f,.09f),black);
        Part(sign,"Trim",new Vector3(0,-.129f,0),new Vector3(.604f,.015f,.096f),brass);
        Print(sign,"3-004",new Vector3(0,.046f,-.047f),Vector3.zero,.5f,.127f);
        Print(sign,"DEAN GAO’S OFFICE",new Vector3(0,-.065f,-.047f),Vector3.zero,.53f,.064f);
    }
    Transform MakeKey(Transform desk)
    {
        var frame=Group(desk,"Desk nameplate",new Vector3(.52f,.868f,.32f));
        deskSign = frame;
        Part(frame,"Brass edge",Vector3.zero,new Vector3(.51f,.125f,.048f),brass);
        Part(frame,"Black enamel",new Vector3(0,0,.025f),new Vector3(.49f,.109f,.006f),black);
        Print(frame,"DEAN GAO",new Vector3(0,0,.03f),Vector3.up*180,.44f,.096f);

        var root=Group(desk,"Room 3-006 key",new Vector3(-.63f,.805f,-.06f));
        Part(root,"Key plinth",new Vector3(0,.014f,0),new Vector3(.28f,.028f,.14f),black);
        Part(root,"Gold inlay",new Vector3(0,.03f,0),new Vector3(.26f,.007f,.125f),brass);
        Part(root,"Key stem",new Vector3(0,.151f,0),new Vector3(.021f,.232f,.02f),luminous);
        for(int i=0;i<3;i++)
            Part(root,"Bit",new Vector3(.027f,.061f+.027f*i,0),new Vector3(i==1?.039f:.065f,.016f,.019f),luminous);
        for(int i=0;i<16;i++)
        {
            float a=22.5f*i;
            Quaternion turn=Quaternion.Euler(0,0,a);
            Part(root,"Bow",new Vector3(0,.297f,0)+turn*Vector3.up*.062f,new Vector3(.027f,.019f,.022f),luminous).localRotation=turn;
        }
        Print(root,"3-006",new Vector3(0,.015f,.072f),Vector3.up*180,.205f,.028f);
        var glow=Group(root,"Key light",new Vector3(0,.25f,.07f)).gameObject.AddComponent<Light>();
        glow.type=LightType.Point; glow.range=.78f; glow.intensity=1.05f;
        glow.color=new Color(1,.61f,.22f); glow.shadows=LightShadows.None;
        return root;
    }
    Transform MakeLetter(Transform table)
    {
        var letter=Group(table,"Final test note",new Vector3(-.09f,.553f,-.035f));
        letter.localRotation=Quaternion.Euler(0,7,0);
        Part(letter,"Folded paper",Vector3.zero,new Vector3(.212f,.005f,.273f),paper);
        Part(letter,"Header",new Vector3(0,.003f,.089f),new Vector3(.186f,.001f,.047f),black);
        Print(letter,"YOUR FINAL TEST",new Vector3(0,.004f,.089f),Vector3.right*90,.175f,.034f);
        for(int i=0;i<5;i++)
            Part(letter,"Ink",new Vector3(0,.003f,.035f-.026f*i),new Vector3(.158f-i%3*.025f,.001f,.004f),black);
        Part(letter,"Seal",new Vector3(.054f,.005f,-.096f),new Vector3(.04f,.003f,.04f),brass,true);
        return letter;
    }
    Transform MountLock(Transform leaf)
    {
        var mount=Group(leaf,"Three-ring brass lock",new Vector3(.5485f,.98f,.057f));
        var casing=Part(mount,"Antique brass",new Vector3(0,0,-.018f),new Vector3(.515f,.016f,.515f),brass,true);
        casing.localRotation=Quaternion.Euler(90,0,0);
        return mount;
    }
    public void Dispose()
    {
        foreach(var mat in finishes) Object.Destroy(mat);
    }
}
