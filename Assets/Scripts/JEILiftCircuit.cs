using System;

/// <summary>Four directional bits per tile. West feeds cell 0, east leaves cell 15.</summary>
public sealed class JEILiftCircuit
{
    public const int Size = 4;
    public const int Count = Size * Size;
    public const int North = 1, East = 2, South = 4, West = 8;
    static readonly int[] Offsets = { -Size, 1, Size, -1 };

    // Build a continuous path first, then rotate its pieces. Unused cells are decoys.
    static readonly int[][] Routes =
    {
        new[] { 0, 1, 5, 4, 8, 9, 10, 6, 7, 11, 15 },
        new[] { 0, 4, 5, 6, 2, 3, 7, 11, 10, 14, 15 },
        new[] { 0, 1, 2, 6, 5, 9, 13, 14, 10, 11, 15 },
        new[] { 0, 4, 8, 9, 5, 6, 7, 11, 10, 14, 15 }
    };

    readonly int[] initial = new int[Count];
    readonly int[] ports = new int[Count];
    readonly int[] queue = new int[Count];
    int powered;
    public bool Connected => IsLive(Count - 1) && (ports[Count - 1] & East) != 0;
    public bool IsLive(int index) => (powered & (1 << index)) != 0;
    public int Ports(int index) => ports[index];

    public JEILiftCircuit(int seed)
    {
        var random = new Random(seed);
        var route = Routes[random.Next(Routes.Length)];
        ports[0] = West;
        ports[Count - 1] = East;
        for (int i = 1; i < route.Length; i++)
        {
            int a = route[i - 1], b = route[i];
            int dir = Array.IndexOf(Offsets, b - a);
            ports[a] |= 1 << dir;
            ports[b] |= 1 << ((dir + 2) % 4);
        }
        for (int i = 0; i < Count; i++)
        {
            if (ports[i] == 0) ports[i] = random.Next(2) == 0 ? East | West : North | East;
            for (int spin = random.Next(4); spin > 0; spin--) ports[i] = Next(ports[i]);
        }
        Propagate();
        // A different route through a decoy is valid, but never start with a closed circuit.
        if (Connected)
        {
            do ports[0] = Next(ports[0]); while ((ports[0] & West) != 0);
            Propagate();
        }
        Array.Copy(ports, initial, Count);
    }

    static int Next(int mask) => ((mask << 1) & 15) | (mask >> 3);

    public void Rotate(int index)
    {
        if (Connected) return;
        ports[index] = Next(ports[index]);
        Propagate();
    }

    public void Reset()
    {
        Array.Copy(initial, ports, Count);
        Propagate();
    }

    void Propagate()
    {
        powered = 0;
        if ((ports[0] & West) == 0) return;
        int head = 0, tail = 1;
        queue[0] = 0;
        powered = 1;
        while (head < tail)
        {
            int cell = queue[head++];
            for (int d = 0; d < 4; d++)
            {
                if ((ports[cell] & (1 << d)) == 0) continue;
                if ((d == 1 && cell % Size == Size - 1) || (d == 3 && cell % Size == 0)) continue;
                int next = cell + Offsets[d];
                if (next < 0 || next >= Count || IsLive(next)) continue;
                if ((ports[next] & (1 << ((d + 2) % 4))) == 0) continue;
                powered |= 1 << next;
                queue[tail++] = next;
            }
        }
    }
}
