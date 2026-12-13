using System;

/// <summary>Tracks viewed photographs independently from temporary interface states.</summary>
public sealed class JEIArchiveProgress
{
    public enum Chapter { Opening, Building, LearningSpaces, Memories, ReturnArchives, Restoring, Completed }

    readonly bool[][] viewed;
    public Chapter CurrentChapter { get; private set; } = Chapter.Opening;
    public int Total { get; }
    public int Collected { get; private set; }
    public event Action Changed;

    public JEIArchiveProgress(int[] counts)
    {
        if (counts == null || counts.Length != 6) throw new ArgumentException("Six archive categories are required.");
        viewed = new bool[counts.Length][];
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] <= 0) throw new ArgumentException("Every archive category requires at least one photo.");
            viewed[i] = new bool[counts[i]];
            Total += counts[i];
        }
    }

    public void Begin()
    {
        if (CurrentChapter != Chapter.Opening) return;
        CurrentChapter = Chapter.Building;
        Changed?.Invoke();
    }

    public int Count(int group)
    {
        int count = 0;
        foreach (bool entry in viewed[group]) if (entry) count++;
        return count;
    }

    public int GroupSize(int group) => viewed[group].Length;
    public bool IsViewed(int group, int index) => viewed[group][index];
    public bool IsComplete(int group) => Count(group) == GroupSize(group);

    public int TrackedGroup
    {
        get
        {
            if (CurrentChapter < Chapter.Building || CurrentChapter > Chapter.Memories) return -1;
            for (int group = 0; group < viewed.Length; group++)
                if (IsAvailable(group) && !IsComplete(group)) return group;
            return -1;
        }
    }

    public bool IsAvailable(int group)
    {
        if (CurrentChapter == Chapter.Opening) return false;
        int firstChapter = group < 3 ? 1 : group < 5 ? 2 : 3;
        return (int)CurrentChapter >= firstChapter;
    }

    public int FirstUnseen(int group)
    {
        for (int i = 0; i < viewed[group].Length; i++)
            if (!viewed[group][i]) return i;
        return 0;
    }

    public bool MarkViewed(int group, int index)
    {
        if (!IsAvailable(group) || viewed[group][index]) return false;
        viewed[group][index] = true;
        Collected++;
        if (CurrentChapter == Chapter.Building && IsComplete(0) && IsComplete(1) && IsComplete(2))
            CurrentChapter = Chapter.LearningSpaces;
        if (CurrentChapter == Chapter.LearningSpaces && IsComplete(3) && IsComplete(4))
            CurrentChapter = Chapter.Memories;
        if (CurrentChapter == Chapter.Memories && IsComplete(5))
            CurrentChapter = Chapter.ReturnArchives;
        Changed?.Invoke();
        return true;
    }

    // The penalty affects only unfinished work in the room where the player was caught.
    internal void ResetPartialSet(int group)
    {
        int removed = Count(group);
        if (removed == 0 || IsComplete(group)) return;
        Array.Clear(viewed[group], 0, viewed[group].Length);
        Collected -= removed;
        Changed?.Invoke();
    }

    public bool BeginRestore()
    {
        if (CurrentChapter != Chapter.ReturnArchives || Collected != Total) return false;
        CurrentChapter = Chapter.Restoring;
        Changed?.Invoke();
        return true;
    }

    public void Complete()
    {
        if (CurrentChapter != Chapter.Restoring) return;
        CurrentChapter = Chapter.Completed;
        Changed?.Invoke();
    }
}
