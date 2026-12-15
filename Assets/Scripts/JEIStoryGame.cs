using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Coordinates the story with the existing menu, player, map and archive interfaces.</summary>
[DefaultExecutionOrder(-40)]
public sealed class JEIStoryGame : MonoBehaviour
{
    static readonly int[] GroupFloor = { 1, 1, 2, 3, 4, 5 };
    static readonly (string title, string location)[] Objectives =
    {
        ("Recover exterior archives", "Room 1-005"),
        ("Recover first-floor archives", "Room 1-004"),
        ("Recover second-floor archives", "Room 2-001"),
        ("Recover third-floor archives", "Room 3-006"),
        ("Recover fourth-floor archives", "Desks behind the elevator"),
        ("Recover campus event archives", "Fifth-floor bench")
    };

    JEIStructureView view;
    JEITourHUD menu;
    JEIOpeningDirector opening;
    JEIDeanDirector dean;
    JEIStoryMap map;
    internal JEIOfficeTrial Trial { get; private set; }
    internal JEILiftFault LiftFault { get; private set; }
    void OnDestroy()
    {
        Trial?.Dispose();
        LiftFault?.Dispose();
    }
    internal void BeginOfficeScene()
    {
        map.ShowHUD(false);
        InteractionPrompt = null;
        dean.BeginFinalTest();
    }
    JEIArchiveUI archiveUI;
    JEIStoryDialog dialog;
    JEIArchiveProgress progress;
    Transform[] stacks;
    bool terminalOpen, endingScreen, started;
    int closeFrame = -1;
    internal string InteractionPrompt { get; private set; }
    string notice;
    float noticeUntil;
    GUIStyle noticeStyle;
    readonly RaycastHit[] interactionHits = new RaycastHit[12];

    public bool BlocksGameplay => started && (LiftFault?.PanelOpen == true || Trial?.Busy == true || (dean && dean.Capturing) || (opening && opening.BlocksGameplay) || (archiveUI && archiveUI.IsOpen) || (map && map.IsOpen) || terminalOpen || endingScreen || closeFrame == Time.frameCount);
    internal bool EndingVisible => endingScreen;
    public bool ConsumesMenuInput => BlocksGameplay;
    public JEIArchiveProgress Progress => progress;

    public void BeginStory(JEIStructureView building, JEITourHUD hud)
    {
        if (started) return;
        started = true;
        view = building;
        menu = hud;
        var photos = JEIArchiveCatalog.Load();
        progress = new JEIArchiveProgress(photos.Select(group => group.Length).ToArray());
        stacks = JEIArchivePlacement.Create(view);
        Trial = new JEIOfficeTrial(this,view,menu);
        map = gameObject.AddComponent<JEIStoryMap>();
        map.Initialize(view, MapObjectives);
        map.OnClosed += () =>
        {
            JEIAudio.Play(JEISound.UIClick);
            CloseModal();
        };
        archiveUI = gameObject.AddComponent<JEIArchiveUI>();
        archiveUI.Initialize(photos, progress, CloseModal);
        archiveUI.PhotographRecovered += OnPhotographRecovered;
        dialog = gameObject.AddComponent<JEIStoryDialog>();
        progress.Changed += RefreshProgress;
        opening = gameObject.AddComponent<JEIOpeningDirector>();
        opening.Initialize(view, OpeningFinished);
        opening.SetInputAvailability(() => !BlocksGameplay && !menu.IsMenuOpen && view.IsWalking);
        RefreshProgress();
        dean = gameObject.AddComponent<JEIDeanDirector>();
        dean.Initialize(view, this, opening, menu);
        if (menu.Lift) LiftFault = menu.Lift.AttachFault(this, dean);
        opening.BeginOpening();
    }

    void OpeningFinished()
    {
        progress.Begin();
        map.ShowHUD(true);
        Notice("MISSION ACCEPTED\nFlashlight Acquired\nRecover the missing archives.");
    }

    void LateUpdate()
    {
        if (started) Trial?.SyncVisibility(view.IsWalking);
    }

    void Update()
    {
        if (!started || !opening || menu.IsMenuOpen || (dean && dean.Capturing))
        {
            if (map) map.ShowHUD(false);
            return;
        }
        if (LiftFault?.Active == true)
        {
            map.ShowHUD(view.IsWalking && !LiftFault.PanelOpen);
            InteractionPrompt = null;
            if (view.IsWalking) LiftFault.Tick();
            return;
        }
        if (Trial.Busy) { Trial.Tick(); return; }
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (opening.IsEnding)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) opening.SkipEnding();
            return;
        }
        if (terminalOpen)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) opening.CloseArchiveTerminal();
            return;
        }
        if (opening.BlocksGameplay) return;
        if (archiveUI.IsOpen)
        {
            archiveUI.HandleInput();
            return;
        }
        if (map.IsOpen)
        {
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.mKey.wasPressedThisFrame) map.CloseMap();
            return;
        }
        if (endingScreen) return;
        if (!view.IsWalking) { map.ShowHUD(false); return; }
        if (closeFrame == Time.frameCount) return;
        Trial.Tick();
        map.ShowHUD(progress.CurrentChapter != JEIArchiveProgress.Chapter.Opening);
        if (keyboard.mKey.wasPressedThisFrame)
        {
            JEIAudio.Play(JEISound.UIClick);
            map.OpenMap();
            OpenModal();
            return;
        }
        if (keyboard.jKey.wasPressedThisFrame)
        {
            JEIAudio.Play(JEISound.UIClick);
            archiveUI.OpenJournal();
            OpenModal();
            return;
        }
        InteractionPrompt = Trial.Prompt();
        if (InteractionPrompt != null)
        {
            if (keyboard.eKey.wasPressedThisFrame) Trial.Interact();
            return;
        }
        int target = FindStack();
        bool terminal = FindTerminal();
        InteractionPrompt = terminal ? "G — Access Archive Terminal" : target < 0 ? null :
            !progress.IsAvailable(target) ? "Archive Not Yet Available" :
            progress.IsComplete(target) ? "G — View Archive" : "G — Collect Archive";
        if (InteractionPrompt == null && dean.CanTalk)
        {
            InteractionPrompt = "G — Talk to Dean Gao";
            if (keyboard.gKey.wasPressedThisFrame) dean.Talk();
        }
        else if (keyboard.gKey.wasPressedThisFrame) Interact(target, terminal);
    }

    void Interact(int target, bool terminal)
    {
        if (terminal)
        {
            ShowTerminal();
        }
        else if (target >= 0 && progress.IsAvailable(target))
        {
            JEIAudio.PlayAt(JEISound.ArchivePaper, stacks[target].position);
            archiveUI.OpenSet(target);
            OpenModal();
        }
    }

    public bool TryInteract()
    {
        if (!started || !view.IsWalking || BlocksGameplay || menu.IsMenuOpen || LiftFault?.Active == true) return false;
        int target = FindStack();
        bool terminal = FindTerminal();
        if (!terminal && (target < 0 || !progress.IsAvailable(target))) return false;
        Interact(target, terminal);
        return true;
    }

    int FindStack()
    {
        var tour = view.walkPlayer.GetComponent<JEITourController>();
        Vector3 eye = tour.transform.TransformPoint(Vector3.up * 1.65f);
        int nearest = -1;
        float nearestDistance = 2.5f;
        for (int i = 0; i < stacks.Length; i++)
        {
            if (!stacks[i] || (i == 3 && !Trial.RecoveredKey)) continue;
            Vector3 delta = stacks[i].position - eye;
            float distance = delta.magnitude;
            if (distance >= nearestDistance || Vector3.Dot(tour.view.forward, delta.normalized) < .90f) continue;
            if (!HasClearInteractionPath(eye, delta, distance, stacks[i])) continue;
            nearest = i;
            nearestDistance = distance;
        }
        return nearest;
    }

    bool FindTerminal()
    {
        var terminal = opening.ArchiveTerminalTarget;
        if (!terminal || dean.UnfinishedEscape != 0) return false;
        var tour = view.walkPlayer.GetComponent<JEITourController>();
        Vector3 eye = tour.transform.TransformPoint(Vector3.up * 1.65f);
        if (terminal.InverseTransformPoint(eye).z >= -.16f) return false;
        Vector3 delta = terminal.TransformPoint(new Vector3(0f, .42f, -.04f)) - eye;
        float distance = delta.magnitude;
        return distance < 2.5f && Vector3.Dot(tour.view.forward, delta.normalized) > .90f &&
               HasClearInteractionPath(eye, delta, distance, terminal);
    }

    internal bool HasClearInteractionPath(Vector3 eye, Vector3 delta, float distance, Transform target)
    {
        Vector3 direction = delta / distance;
        var hits = interactionHits;
        int count = Physics.RaycastNonAlloc(eye, direction, hits, distance - .08f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
        {
            hits = Physics.RaycastAll(eye, direction, distance - .08f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }
        Transform player = view.walkPlayer.transform;
        for (int i = 0; i < count; i++)
        {
            Transform part = hits[i].transform;
            if (!part.IsChildOf(player) && !part.IsChildOf(target)) return false;
        }
        return true;
    }

    Vector3[] MapObjectives(int floor)
    {
        if (LiftFault?.Active == true) return Array.Empty<Vector3>();
        if (progress.CurrentChapter == JEIArchiveProgress.Chapter.ReturnArchives && floor == 6)
            return opening.ArchiveTerminalTarget ? new[] { opening.ArchiveTerminalTarget.position } : Array.Empty<Vector3>();
        int group = progress.TrackedGroup;
        if (group == 3 && floor == 3) return new[] { Trial.Objective(stacks[3].position) };
        return group >= 0 && GroupFloor[group] == floor && stacks[group]
            ? new[] { stacks[group].position }
            : Array.Empty<Vector3>();
    }

    internal void RefreshProgress()
    {
        Trial.Sync();
        for (int i = 0; i < stacks.Length; i++)
            if (stacks[i]) JEIArchivePlacement.SetAvailable(stacks[i], progress.IsAvailable(i) && (i != 3 || Trial.RecoveredKey), progress.IsComplete(i));

        if (LiftFault?.Active == true)
        {
            map.PresentObjective(40, "Restore the elevator power.", "Use the panel beside the doors");
            return;
        }
        int group = progress.TrackedGroup;
        if (group == 3 && Trial.ShowObjective(map)) return;
        if (group >= 0)
        {
            var objective = Objectives[group];
            map.PresentObjective(group, objective.title,
                $"{objective.location}  ·  {progress.Count(group)} / {progress.GroupSize(group)}");
        }
        else if (progress.CurrentChapter == JEIArchiveProgress.Chapter.ReturnArchives)
            map.PresentObjective(Objectives.Length, "Return the recovered archives", "Archive Room  ·  Floor 6");
        else
            map.PresentObjective(-1);
    }

    internal void OpenModal()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        map.ShowHUD(false);
        InteractionPrompt = null;
    }

    void OnPhotographRecovered(int group)
    {
        bool completed = progress.IsComplete(group);
        Notice((completed ? "Archive Set Complete" : "Archive Collected") +
            $"\nPhotographs Recovered: {progress.Collected} / {progress.Total}");
    }

    internal void CloseModal()
    {
        closeFrame = Time.frameCount;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        map.ShowHUD(true);
    }

    internal void Notice(string message)
    {
        notice = message;
        noticeUntil = Time.unscaledTime + 3f;
    }

    bool StartRestoration()
    {
        if (!progress.BeginRestore()) return false;
        terminalOpen = false;
        dialog.ShowSkip(opening.SkipEnding);
        return true;
    }

    void ShowTerminal()
    {
        bool ready = progress.CurrentChapter == JEIArchiveProgress.Chapter.ReturnArchives;
        terminalOpen = opening.OpenArchiveTerminal(progress.Collected, progress.Total, CloseTerminal,
            ready ? StartRestoration : null, ShowEnding);
        if (!terminalOpen) return;
        map.ShowHUD(false);
        InteractionPrompt = null;
    }

    void CloseTerminal()
    {
        terminalOpen = false;
        CloseModal();
    }

    void ShowEnding()
    {
        progress.Complete();
        endingScreen = true;
        OpenModal();
        int completed = Enumerable.Range(0, stacks.Length).Count(progress.IsComplete);
        dialog.Show(progress.Collected, progress.Total, completed, stacks.Length, ContinueExploring, menu.ReturnToMainMenu);
    }

    void ContinueExploring()
    {
        dialog.Hide();
        opening.ResumeAfterEnding(() =>
        {
            endingScreen = false;
            CloseModal();
        });
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || Time.unscaledTime >= noticeUntil ||
            !started || menu.IsMenuOpen || BlocksGameplay || !view.IsWalking ||
            progress.CurrentChapter == JEIArchiveProgress.Chapter.Opening) return;
        float scale = Screen.height / JEICinematicUI.ReferenceResolution.y;
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        noticeStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            normal = { textColor = JEICinematicUI.Text }
        };
        GUI.Label(new Rect((width - 600) / 2, 72, 600, 108), notice, noticeStyle);
        GUI.matrix = oldMatrix;
    }
}
