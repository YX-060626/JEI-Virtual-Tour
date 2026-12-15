using UnityEngine;
using Chapter = JEIArchiveProgress.Chapter;
using Cue = JEIDeanSound.Cue;

[DefaultExecutionOrder(70)]
public sealed class JEIDeanDirector : MonoBehaviour
{
    public enum State { Patrol, Alert, Investigate, Chase, Search, Catch, Friendly }
    enum EventState { Dormant, Pending, Active, Escaped }
    readonly EventState[] events = new EventState[7];
    JEIDeanSettings cfg;
    JEIDeanSettings.Route route;
    JEIStructureView building;
    JEITourController player;
    CharacterController controller;
    JEITourHUD menu;
    JEIStoryGame story;
    JEIOpeningDirector opening;
    JEIDeanActor actor;
    JEIDeanNavigation nav;
    JEIDeanSenses senses;
    JEIDeanSound sound;
    JEIDeanHUD hud;
    JEIArchiveProgress progress;
    JEIEndurance energy;
    Vector3 lastKnown;
    float lesson, stateTime, lost, talkTimer, protection, flash, retrySpawn, conversion;
    bool special, thirdPerson, turning, announced, librarySeen, atLastPoint;
    Quaternion caughtView;
    int captureFrame;
    public int Floor { get; private set; }
    public int TimesCaught { get; private set; }
    public State Current { get; private set; }
    public bool Capturing => Current == State.Catch;
    // Leaving during the retry grace period does not erase a pending event. The normal
    // archive chapters remain untouched, even if the player completes both sets out of order.
    public int UnfinishedEscape => events[4]==EventState.Pending ? 4 : events[5]==EventState.Pending ? 5 : 0;
    public bool CanTalk => actor != null && actor.Friendly && Floor == 6 && !sound.Talking &&
        Vector3.Distance(actor.Face,player.EyePosition)<cfg.talkRange &&
        Vector3.Dot((actor.Face-player.EyePosition).normalized,player.view.forward)>.72f &&
        senses.Clear(actor.Face,player.EyePosition);

    public void Talk() { if (CanTalk) sound.RandomLine(18,20); }

    public void Initialize(JEIStructureView view, JEIStoryGame game, JEIOpeningDirector intro, JEITourHUD tourMenu)
    {
        cfg = Resources.Load<JEIDeanSettings>("Dean/Encounters");
        if(!cfg || !cfg.serious || !cfg.friendly)
        {
            Debug.LogError("Missing Dean encounter configuration or prefabs.");
            enabled = false;
            return;
        }
        building = view;
        story = game;
        menu = tourMenu;
        opening = intro;
        player = view.walkPlayer.GetComponent<JEITourController>();
        controller = view.walkPlayer.GetComponent<CharacterController>();
        player.speed = cfg.walking;
        player.runSpeed = cfg.sprint;
        player.Endurance = energy = new JEIEndurance(cfg);
        actor = new JEIDeanActor(cfg,view.transform.parent,player.view.GetComponent<Camera>());
        senses = new JEIDeanSenses(player,cfg,opening);
        nav = new JEIDeanNavigation(actor,cfg,senses);
        sound = new JEIDeanSound(view.transform.parent,cfg);
        hud = new JEIDeanHUD(menu.Interface, menu.DisplayFont, Retry);
        progress = story.Progress;
        progress.Changed += ArchiveChanged;
    }

    void ArchiveChanged()
    {
        // Latch completion even inside the photo viewer. No AI time passes until control resumes.
        for (int n=4; n<=5; n++)
            if (events[n] == EventState.Dormant && progress.IsComplete(n)) events[n] = EventState.Pending;
    }

    void OnDestroy()
    {
        if(progress != null) progress.Changed -= ArchiveChanged;
        nav?.Close();
        actor?.Dispose();
        hud?.Dispose();
    }

    internal bool Escaping => Current == State.Chase || Capturing ||
        (special && (events[Floor] == EventState.Active || events[Floor] == EventState.Pending));

    internal void BeginLiftFailure()
    {
        nav.Freeze(true);
        sound.Depart();
        sound.Sting();
    }

    internal void BeginFinalTest()
    {
        if (Floor != 3) ChangeFloor(3);
        sound.Depart();
        Enter(State.Patrol);
        nav.Disable();
        actor.Position(story.Trial.Speaker, building.floors[2].forward);
        sound.Say(22, true);
    }

    void DuringFinalTest(float dt)
    {
        // The trial owns the existing actor. Neither modal puzzle pauses its music.
        bool pause = menu.IsMenuOpen || !building.IsWalking;
        sound.Pause(pause);
        if (pause) { hud.Show(false); return; }
        if (story.Trial.Staging) actor.Animate(dt,true);
        else if (actor.Root.gameObject.activeSelf) actor.Enable(false);
        sound.Mix(Cue.Exploration,story.Trial.Speaker + Vector3.up * 1.55f,energy.Fatigue,false,dt);
        if (story.BlocksGameplay)
        {
            hud.Show(false);
            if (story.Trial.Staging) hud.Caption(sound.Subtitle);
        }
        else
        {
            hud.Show(true);
            hud.Tick(energy,sound.Subtitle,null);
        }
    }

    void LateUpdate()
    {
        if (progress == null || progress.CurrentChapter == Chapter.Opening) return;
        float dt = Time.deltaTime;
        if (story.LiftFault?.Active == true)
        {
            bool paused = menu.IsMenuOpen || !building.IsWalking;
            sound.Pause(paused);
            story.LiftFault.PauseVoice(paused);
            hud.Show(false);
            if (!paused)
            {
                sound.Mix(Cue.Exploration, actor.Face, 0, false, dt, outage: true);
                if (!story.LiftFault.PanelOpen) hud.Caption(story.LiftFault.Caption);
            }
            return;
        }
        if (story.Trial.Isolated) { DuringFinalTest(dt); return; }
        bool cinematic = progress.CurrentChapter == Chapter.Restoring;
        bool blocked = !Capturing && (menu.IsMenuOpen || !building.IsWalking || (story.BlocksGameplay && !cinematic));
        nav.Freeze(blocked || Capturing);
        bool ending = story.EndingVisible && !menu.IsMenuOpen;
        sound.Pause(blocked && !ending);
        if (blocked)
        {
            hud.Show(false);
            if (progress.CurrentChapter==Chapter.Completed && !actor.Friendly)
            {
                sound.Pause(false);
                Restore(dt,true);
            }
            if (announced && ending)
            {
                sound.Mix(Cue.Restored, actor.Face,0,false,Time.unscaledDeltaTime);
                hud.Caption(sound.Subtitle);
            }
            return;
        }
        if (Capturing) { CaptureTick(dt); return; }
        bool finished = progress.CurrentChapter == Chapter.Completed;
        if (cinematic || finished)
        {
            hud.Show(false);
            Restore(dt,finished);
            if (cinematic) return;
        }
        UpdateFloor();
        protection = Mathf.Max(0,protection-dt);
        lesson += dt;
        if (actor.Friendly)
        {
            if (Floor == 6) nav.Face(player.transform.position,dt);
            actor.Animate(dt,false);
        }
        else if (route != null)
        {
            bool pending = special && events[Floor] == EventState.Pending;
            if (!nav.Active && (!special || pending) && protection<=0 && (retrySpawn-=dt)<=0)
            {
                retrySpawn = .45f;
                if (nav.Spawn(player.transform.position,special))
                {
                    Enter(State.Patrol);
                    if (pending) BeginEvent();
                }
            }
            if (nav.Active)
            {
                TickAI(dt);
                actor.Animate(dt, Current == State.Chase || Current == State.Alert || Capturing);
            }
            if (flash>0)
            {
                flash = Mathf.Max(0,flash-dt);
                float t=flash/cfg.flashDuration;
                opening.FlashCircuit(Floor,t*(.24f+.22f*Mathf.Sin(4*Mathf.PI*t)));
            }
        }
        else if (Floor == 6)
        {
            nav.Face(player.transform.position,dt);
            actor.Animate(dt,false);
        }
        string hint = UnfinishedEscape!=0 && Floor!=UnfinishedEscape ? $"Return to Floor {UnfinishedEscape} to finish your escape." :
            protection>0 ? $"Protection   {Mathf.CeilToInt(protection)} s" :
            special && events[Floor]==EventState.Active ? "Leave this floor via the stairs or lift." :
            Floor==1 && !announced && lesson>4 && lesson<14 ? "Run with Shift. Walk to catch your breath." : null;
        hud.Show(!Capturing);
        hud.Tick(energy,sound.Subtitle,hint);
        bool nearby = nav.Active && Vector3.Distance(player.transform.position,actor.Root.position)<cfg.near;
        Cue cue = finished ? Cue.Restored : Current == State.Chase ? Cue.Pursuit :
            nearby || Current == State.Search || Current == State.Investigate || Current == State.Alert ? Cue.Danger : Cue.Exploration;
        sound.Mix(cue,actor.Face,energy.Fatigue,Current==State.Search,dt);
    }

    void UpdateFloor()
    {
        // The lift disables the CharacterController in transit. A stair half-landing, a jump,
        // a nearby door or passing a floor while travelling cannot complete an escape.
        if (!controller.enabled || !controller.isGrounded) return;
        float height = player.transform.position.y;
        for (int i=0;i<building.floors.Length;i++)
        {
            if (Mathf.Abs(height-building.floors[i].position.y)>cfg.floorTolerance) continue;
            if (Floor != i+1) ChangeFloor(i+1);
            return;
        }
    }

    void ChangeFloor(int next)
    {
        if (events[Floor]==EventState.Active) events[Floor]=EventState.Escaped;
        if (flash>0) opening.FlashCircuit(Floor,0);
        flash=lost=retrySpawn=0;
        nav.Close();
        sound.Depart();
        Floor=next;
        if (actor.Friendly) return;
        actor.Enable(false);
        actor.LightOnFloor(next);
        Current=State.Patrol;
        route=cfg.Floor(next);
        special=next==4 || next==5;
        if (route != null) nav.Open(building.floors[next-1],route);
        if (next==4 && !librarySeen && events[next]==EventState.Dormant)
        {
            librarySeen=true;
            sound.Say(15,false,true);
        }
        if (next==6) PlaceInArchive();
    }

    void PlaceInArchive()
    {
        var point=building.floors[5].TransformPoint(cfg.friendlySpot.x,.02f,cfg.friendlySpot.y);
        actor.LightOnFloor(6);
        actor.Position(point,Vector3.ProjectOnPlane(player.transform.position-point,Vector3.up).normalized);
        actor.Animate(0,false);
    }

    void BeginEvent()
    {
        events[Floor]=EventState.Active;
        // The completed stack is a one-off clue. Further pursuit requires actual sight or sound.
        lastKnown=player.transform.position;
        nav.Face(lastKnown,1);
        Enter(State.Chase);
        flash=cfg.flashDuration;
        sound.Sting();
        sound.EventLine(Floor==4 ? 4 : 17);
    }

    void Enter(State next)
    {
        Current=next;
        stateTime=lost=0;
        atLastPoint=false;
        nav.Halt();
        if (next==State.Patrol) talkTimer=Interval(cfg.patrolTalk);
        if (next==State.Chase) talkTimer=Interval(cfg.chaseTalk);
        if (next==State.Alert)
        {
            sound.Sting();
            if (Random.value < .5f) sound.EventLine(4); else sound.EventLine(0);
        }
        if (next==State.Search) sound.RandomLine(9,11);
    }
    static float Interval(Vector2 range) => Random.Range(range.x,range.y);

    void TickAI(float dt)
    {
        stateTime+=dt;
        Vector3 pos=player.transform.position;
        float distance=Vector3.Distance(actor.Root.position,pos);
        bool sameLevel=controller.enabled && Mathf.Abs(pos.y-building.floors[Floor-1].position.y)<1.1f;
        bool sees=sameLevel && senses.Sees(actor,distance,route);
        bool hears=sameLevel && !sees && senses.Heard(route,distance,dt);
        if (sees || hears) { lastKnown=pos; atLastPoint=false; }
        if (Current==State.Chase)
        {
            if (sameLevel && distance<=cfg.catchRadius && senses.Clear(actor.Face,player.EyePosition) &&
                senses.Clear(actor.Root.position+Vector3.up,pos+Vector3.up))
            {
                BeginCapture();
                return;
            }
            lost = sees ? 0 : lost+dt;
            if (!special && lost>=cfg.loseSeconds)
            {
                Enter(State.Search);
                return;
            }
            if (lost>cfg.loseSeconds && nav.Arrived) atLastPoint=true;
            if (special && atLastPoint) nav.Sweep(cfg.searchSpeed,dt);
            else nav.Travel(lastKnown,route.chase,dt);
            if ((talkTimer-=dt)<=0) { sound.RandomLine(5,8); talkTimer=Interval(cfg.chaseTalk); }
            return;
        }
        if (sees)
        {
            if (Current==State.Search) Enter(State.Chase);
            else if (Current!=State.Alert) Enter(State.Alert);
            else if (stateTime>=cfg.confirmSeconds) Enter(State.Chase);
            nav.Face(lastKnown,dt);
            return;
        }
        if (hears || Current==State.Alert) Enter(State.Investigate);
        switch(Current)
        {
            case State.Patrol:
                nav.Sweep(route.patrol,dt);
                if ((talkTimer-=dt)<=0) { sound.RandomLine(0,3); talkTimer=Interval(cfg.patrolTalk); }
                break;
            case State.Investigate:
                nav.Travel(lastKnown,cfg.searchSpeed,dt);
                if ((stateTime>.45f && nav.Arrived) || stateTime>5) Enter(State.Search);
                break;
            case State.Search:
                if (stateTime>=route.searchSeconds) { Enter(State.Patrol); break; }
                if (stateTime>.35f && nav.Arrived) atLastPoint=true;
                if (atLastPoint)
                {
                    float angle=stateTime*1.1f;
                    nav.Travel(lastKnown+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*2.4f,cfg.searchSpeed,dt);
                }
                else nav.Travel(lastKnown,cfg.searchSpeed,dt);
                break;
        }
    }

    void BeginCapture()
    {
        Enter(State.Catch);
        nav.Face(player.transform.position,1);
        opening.Captured = true;
        if (special) events[Floor]=EventState.Pending;
        thirdPerson=player.IsThirdPerson;
        player.SetThirdPerson(false);
        caughtView=player.view.rotation;
        sound.Sting();
        sound.RandomLine(12,14,true);
        captureFrame=Time.frameCount;
    }
    void CaptureTick(float dt)
    {
        stateTime+=dt;
        Vector3 look=actor.Face-player.EyePosition;
        if (look.sqrMagnitude>.001f)
            player.view.rotation=Quaternion.Slerp(caughtView,Quaternion.LookRotation(look),Mathf.SmoothStep(0,1,stateTime/.48f));
        sound.Mix(Cue.Danger,actor.Face,0,false,dt);
        actor.Animate(dt,true);
        float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(cfg.captureDuration*.53f,cfg.captureDuration,stateTime));
        hud.Capture(alpha,sound.Subtitle,stateTime>=cfg.captureDuration && !sound.Talking,TimesCaught+1,progress,Floor);
    }
    public void Retry()
    {
        if (!Capturing || stateTime<cfg.captureDuration || sound.Talking || Time.frameCount==captureFrame) return;
        TimesCaught++;
        progress.ResetPartialSet(Floor);
        protection=cfg.retryProtection;
        energy.Reset();
        sound.Depart();
        Enter(State.Patrol);
        nav.Disable();
        actor.Enable(false);
        if (flash>0) opening.FlashCircuit(Floor,0);
        retrySpawn=flash=0;
        Vector3 point=nav.World(route.checkpoint)+Vector3.up*.08f;
        player.ReturnToLanding(point,point+Vector3.up*1.65f+Vector3.back*Mathf.Sign(point.z));
        player.SetThirdPerson(thirdPerson);
        opening.Captured = false;
        hud.HidePenalty();
        Cursor.lockState=CursorLockMode.Locked;
        Cursor.visible=false;
    }

    void Restore(float dt, bool completed)
    {
        if (!turning)
        {
            turning=true;
            nav.Close();
            sound.Depart();
            route=null;
            special=false;
            if (!actor.Root.gameObject.activeSelf || Floor!=6) PlaceInArchive();
            Floor=6;
            Current=State.Friendly;
            for(int i=2;i<=5;i++) events[i]=EventState.Escaped;
        }
        if (!completed && !opening.ArchiveRoomLightsRestored)
        {
            nav.Face(player.transform.position,dt);
            actor.Animate(dt,false);
            sound.Mix(Cue.Exploration,actor.Face,0,false,dt);
            return;
        }
        if (!actor.Friendly)
        {
            conversion=completed ? 1 : Mathf.MoveTowards(conversion,1,dt/.95f);
            actor.Animate(dt,false,conversion);
            if (conversion>=1)
            {
                actor.TurnFriendly();
                sound.Say(21,true,true);
                announced=true;
            }
        }
        else if (!completed) actor.Animate(dt,false);
        if (!completed)
        {
            hud.Show(false);
            hud.Caption(sound.Subtitle);
            sound.Mix(Cue.Restored,actor.Face,0,false,dt);
        }
    }
}
