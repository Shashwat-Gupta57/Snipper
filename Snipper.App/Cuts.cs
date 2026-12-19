using Snipper.Core;

namespace Snipper.App;

/// <summary>What is kept of a video, its speed and its sound, with undo. Times are in seconds of the original and fall on its pictures.</summary>
sealed class Cuts
{
    sealed record State(Part[] Kept, double Speed, bool Sound);

    readonly double frame;
    readonly Stack<State> undo = [], redo = [];
    State now;

    public event Action? Changed;
    public double Length { get; }
    public IReadOnlyList<Part> Kept => now.Kept;
    public double Speed => now.Speed;
    public bool Sound => now.Sound;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    /// <summary>The result would not be the same as the original.</summary>
    public bool Any => Speed != 1 || !Sound || Kept.Sum(p => p.Length) < Length - frame / 2;
    public double ResultLength => Kept.Sum(p => p.Length) / Speed;

    public Cuts(double length, double fps)
    {
        (Length, frame) = (length, 1 / fps);
        now = new([new(0, length)], 1, true);
    }

    /// <summary>The nearest start of a picture, or the very end.</summary>
    public double Snap(double t) => t > Length - frame / 2 ? Length : Math.Max(0, Math.Round(t / frame) * frame);

    /// <summary>The part around this time, and whether it is kept. Where two meet, the later one, unless only the earlier is kept.</summary>
    public (Part Part, bool Kept) At(double t)
    {
        foreach (var p in Kept) if (t >= p.Start && t < p.End) return (p, true);
        foreach (var p in Kept) if (t == p.End) return (p, true);
        return (new(Kept.Where(p => p.End <= t).Select(p => p.End).DefaultIfEmpty(0).Max(),
            Kept.Where(p => p.Start > t).Select(p => p.Start).DefaultIfEmpty(Length).Min()), false);
    }

    public bool CanSplit(double t) => Kept.Any(p => t > p.Start && t < p.End);

    public void Split(double t)
    {
        if (CanSplit(t)) Keep(Kept.SelectMany(p => t > p.Start && t < p.End ? new[] { p with { End = t }, p with { Start = t } } : [p]));
    }

    /// <summary>Something always stays.</summary>
    public void Remove(Part part)
    {
        if (Kept.Count > 1) Keep(Kept.Where(p => p != part));
    }

    public void Restore(Part gap) => Keep(Kept.Append(gap).OrderBy(p => p.Start));

    /// <summary>How far an end of a part can be moved: to its neighbour, and until one picture is left.</summary>
    public double Limit(Part part, bool start, double t)
    {
        double before = Kept.Where(p => p.End <= part.Start).Select(p => p.End).DefaultIfEmpty(0).Max();
        double after = Kept.Where(p => p.Start >= part.End).Select(p => p.Start).DefaultIfEmpty(Length).Min();
        return start ? Math.Clamp(t, before, Math.Max(before, part.End - frame)) : Math.Clamp(t, Math.Min(after, part.Start + frame), after);
    }

    public void Replace(Part part, Part by)
    {
        if (part != by) Keep(Kept.Select(p => p == part ? by : p));
    }

    public void SetSpeed(double speed)
    {
        if (speed != Speed) Do(now with { Speed = speed });
    }

    public void SetSound(bool sound)
    {
        if (sound != Sound) Do(now with { Sound = sound });
    }

    public void Undo() => Step(undo, redo);

    public void Redo() => Step(redo, undo);

    void Keep(IEnumerable<Part> parts) => Do(now with { Kept = [.. parts] });

    void Do(State next)
    {
        undo.Push(now);
        redo.Clear();
        now = next;
        Changed?.Invoke();
    }

    void Step(Stack<State> from, Stack<State> to)
    {
        if (!from.TryPop(out var state)) return;
        to.Push(now);
        now = state;
        Changed?.Invoke();
    }
}
