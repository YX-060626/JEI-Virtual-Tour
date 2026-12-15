using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Three detents of 60 degrees per half turn. Each print has its target
/// (moon, open book, key respectively) at twelve o'clock in its unrotated pose.</summary>
internal sealed class JEITrialPanel
{
    const string Art = "OfficeTrial/";
    static readonly Color Gold = new Color32(234,200,143,255);
    static readonly Color Ink = new Color32(55,37,24,255);
    static readonly Color Muted = new Color32(180,192,197,255);
    static readonly Color Ivory = JEICinematicUI.Text;
    static readonly Color Line = new Color32(187,166,130,88);
    static readonly string[] Labels = { "Outer ring", "Middle ring", "Inner ring" };

    readonly int[] initial = new int[3], steps = new int[3];
    readonly Dial door;
    readonly RectTransform screen;
    readonly TMP_FontAsset display;
    readonly Action closed, solved;
    readonly RectTransform note, puzzle;
    readonly Dial dial;
    readonly TMP_Text status;
    float remaining, unlockTime, errorTime;
    readonly float[] start = new float[3];
    const float SnapTime = .24f;
    public bool Visible => screen.gameObject.activeSelf;
    public bool Reading => Visible && note.gameObject.activeSelf;

    // Both representations use exactly the same art, pivot and phase.
    sealed class Dial
    {
        public readonly RectTransform root, cylinder;
        public readonly RectTransform[] rings = new RectTransform[3];
        public Dial(RectTransform parent)
        {
            root = Rect(parent, "Three-ring lock", 0,0,720,720);
            Picture(root,"Escutcheon",720,720);
            for (int i=0;i<3;i++) rings[i] = Picture(root,"Ring"+i,720,720);
            cylinder = Picture(root,"Cylinder",720,720);
            Picture(root,"Index",720,720);
        }
        public void Set(int i, float degrees) => rings[i].localRotation = Quaternion.Euler(0,0,degrees);
    }

    public JEITrialPanel(Transform canvas, TMP_FontAsset font, Transform mount, Action close, Action success)
    {
        display = font;
        closed = close;
        solved = success;
        var surface = Rect(mount,"Door lock face",0,0,720,720);
        surface.localPosition = Vector3.zero;
        surface.localRotation = Quaternion.Euler(0,180,0);
        surface.localScale = Vector3.one * (.51f/720);
        surface.gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        door = new Dial(surface);

        screen = Rect(canvas,"Final test",0,0,0,0);
        Stretch(screen);
        var shade = Picture(screen,"Night",0,0);
        Stretch(shade);
        shade.GetComponent<RawImage>().raycastTarget = true;
        note = Rect(screen,"Letter",0,0,1600,900);
        DrawLetter();
        puzzle = Rect(screen,"Mechanism",0,0,1600,900);
        dial = new Dial(puzzle);
        dial.root.anchoredPosition = new Vector2(-321,0);
        Title(puzzle,"JEI    /    ROOM  3-004",178,133,506,28,17,Gold).characterSpacing = 12;
        var title = Title(puzzle,"The final test",174,168,576,72,54,Ivory);
        if (display) title.font = display;
        Title(puzzle,"Align three symbols beneath the pointer.",178,250,560,40,23,Muted);
        for (int i=0;i<3;i++)
        {
            int ring = i;
            int y = 314 + i*78;
            Rule(puzzle,178,y,491,1,Line);
            Title(puzzle,"0"+(i+1),178,y+16,54,46,17,Gold);
            Title(puzzle,Labels[i],235,y+16,255,46,26,Ivory);
            Button(puzzle,Labels[i]+" counterclockwise","←",514,y+8,70,61,34,()=>Turn(ring,1));
            Button(puzzle,Labels[i]+" clockwise","→",599,y+8,70,61,34,()=>Turn(ring,-1));
        }
        Rule(puzzle,178,548,491,1,Line);
        status = Title(puzzle,"",178,571,540,45,20,Gold);
        status.characterSpacing = 5;
        Button(puzzle,"Unlock","UNLOCK",178,651,271,66,22,Unlock,true);
        Button(puzzle,"Reset","RESET",491,651,178,66,20,Reset);
        Title(puzzle,"Click a ring to turn it. Right-click to reverse.",178,744,570,35,20,Muted);
        Button(screen,"Close test","ESC    /    Close",530,24,240,54,19,Close);
        for (int i=0;i<3;i++) initial[i]=UnityEngine.Random.Range(1,6);
        Array.Copy(initial,steps,3);
        Apply(1);
        screen.gameObject.SetActive(false);
    }

    void DrawLetter()
    {
        var page = Picture(note,"Letter",743,804);
        page.localRotation = Quaternion.Euler(0,0,1.35f);
        void Print(string text, int y, int size, Color tint, bool heading=false)
        {
            var label = Title(page,text,-340,y,680,65,size,tint);
            label.alignment=TextAlignmentOptions.Midline;
            if (heading && display) label.font=display;
        }
        var sepia = new Color32(137,69,44,255);
        Print("OFFICE  OF  DEAN  GAO     /     3-004",58,17,sepia,true);
        Rule(page,-289,132,578,1.6f,sepia);
        Print("YOUR FINAL TEST",176,46,Ink,true);
        Print("I shine at night, but have no light of my own.",300,26,Ink);
        Print("I have many pages, but never speak.",374,26,Ink);
        Print("I open doors, but have no hands.",448,26,Ink);
        Rule(page,-52,565,104,2,sepia);
        Print("<i>From the outer ring to the inner ring.</i>",587,25,Ink);
        Print("<i>Good luck, student.</i>",678,28,sepia);
    }

    public void Open(bool letter)
    {
        note.gameObject.SetActive(letter);
        puzzle.gameObject.SetActive(!letter);
        screen.SetAsLastSibling();
        screen.gameObject.SetActive(true);
        if (letter) JEIAudio.Play(JEISound.ArchivePaper);
        else Feedback();
    }

    void Close()
    {
        if (!Visible || unlockTime>0) return;
        remaining=0;
        Apply(1);
        screen.gameObject.SetActive(false);
        closed();
    }

    bool Ready => Visible && !Reading && remaining<=0 && unlockTime<=0;
    void Feedback()
    {
        status.rectTransform.anchoredPosition=new Vector2(178,-571);
        status.color=Gold;
        status.text="";
        errorTime=0;
    }
    void Turn(int index,int direction)
    {
        if (!Ready) return;
        steps[index]=(steps[index]+direction+6)%6;
        Rotate();
    }
    void Reset()
    {
        if (!Ready) return;
        Array.Copy(initial,steps,3);
        Rotate();
    }
    void Rotate()
    {
        Feedback();
        for (int i=0;i<3;i++) start[i]=dial.rings[i].localEulerAngles.z;
        remaining=SnapTime;
        JEIAudio.Play(JEISound.RingClick);
    }
    void Apply(float t)
    {
        for(int i=0;i<3;i++)
        {
            float angle = Mathf.LerpAngle(start[i],steps[i]*60,Mathf.SmoothStep(0,1,t));
            dial.Set(i,angle);
            door.Set(i,angle);
        }
    }
    void Unlock()
    {
        if (!Ready) return;
        if (steps[0]!=0 || steps[1]!=0 || steps[2]!=0)
        {
            status.color=new Color32(248,142,112,255);
            status.text="INCORRECT COMBINATION";
            errorTime=.42f;
            JEIAudio.Play(JEISound.LatchRefused);
            return;
        }
        status.color=new Color32(179,223,180,255);
        status.text="ACCESS GRANTED";
        unlockTime=1.32f;
        JEIAudio.Play(JEISound.LatchOpen);
    }

    public void Tick(bool escape)
    {
        if (unlockTime>0)
        {
            unlockTime-=Time.unscaledDeltaTime;
            var rotation=Quaternion.Euler(0,0,Mathf.SmoothStep(0,-90,(1.32f-unlockTime)/.68f));
            door.cylinder.localRotation=dial.cylinder.localRotation=rotation;
            if(unlockTime<=0) { Close(); solved(); }
            return;
        }
        if (escape) { Close(); return; }
        if (Reading) return;
        if (errorTime>0)
        {
            errorTime=Mathf.Max(0,errorTime-Time.unscaledDeltaTime);
            status.rectTransform.anchoredPosition=new Vector2(178+Mathf.Sin(errorTime*49)*errorTime*14,-571);
        }
        if (remaining>0)
        {
            remaining=Mathf.Max(0,remaining-Time.unscaledDeltaTime);
            Apply(1-remaining/SnapTime);
            return;
        }
        var mouse=Mouse.current;
        if (mouse==null || (!mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.wasPressedThisFrame)) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dial.root,mouse.position.ReadValue(),null,out var hit)) return;
        float radius=hit.magnitude;
        if (radius>=60 && radius<=322) Turn(radius>235 ? 0 : radius>147 ? 1 : 2, mouse.rightButton.wasPressedThisFrame?1:-1);
    }

    static void Stretch(RectTransform r) { r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one; r.offsetMin=r.offsetMax=Vector2.zero; }
    static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.sizeDelta=new Vector2(w,h);
        rect.anchoredPosition=new Vector2(x,y);
        return rect;
    }
    static RectTransform Picture(Transform parent,string path,float w,float h)
    {
        var rect=Rect(parent,path,0,0,w,h);
        var picture=rect.gameObject.AddComponent<RawImage>();
        picture.texture=Resources.Load<Texture2D>(Art+path);
        picture.raycastTarget=false;
        return rect;
    }
    static RectTransform Area(Transform p,string name,float x,float y,float w,float h)
    {
        var rect=Rect(p,name,x,-y,w,h);
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);
        rect.pivot=Vector2.up;
        rect.anchoredPosition=new Vector2(x,-y);
        return rect;
    }
    static TMP_Text Title(Transform p,string text,float x,float y,float w,float h,int size,Color color)
    {
        var label=Area(p,"Text",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font=JEICinematicUI.Font;
        label.fontSize=size;
        label.color=color;
        label.alignment=TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode=TextWrappingModes.NoWrap;
        label.text=text;
        label.raycastTarget=false;
        return label;
    }
    static void Rule(Transform p,float x,float y,float w,float h,Color color)
    {
        var line=Area(p,"Line",x,y,w,h).gameObject.AddComponent<Image>();
        line.color=color;
        line.raycastTarget=false;
    }
    static void Button(Transform p,string name,string value,int x,int y,int width,int height,int size,UnityEngine.Events.UnityAction action,bool primary=false)
    {
        var area=Area(p,name,x,y,width,height);
        var hit=area.gameObject.AddComponent<Image>();
        hit.color=primary?Gold:Color.clear;
        hit.canvasRenderer.cullTransparentMesh=false;
        var label=Title(area,value,-width*.5f,0,width,height,size,primary ? JEICinematicUI.Background : Gold);
        label.alignment=TextAlignmentOptions.Midline;
        label.characterSpacing=6;
        var button=area.gameObject.AddComponent<Button>();
        button.targetGraphic=primary ? (Graphic)hit : label;
        var colors=button.colors;
        colors.highlightedColor=colors.selectedColor=new Color(1.24f,1.3f,1.65f);
        colors.pressedColor=new Color(.73f,.72f,.7f);
        colors.fadeDuration=.12f;
        button.colors=colors;
        button.navigation=new Navigation { mode=Navigation.Mode.None };
        button.onClick.AddListener(action);
    }
}
