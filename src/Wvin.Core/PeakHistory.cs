namespace Wvin.Core;

/// <summary>Oldest point first. Only the display envelope is retained, never audio samples.</summary>
public sealed class PeakHistory
{
    public const int Count = 96;
    private readonly double[] history = new double[Count];
    private int next;
    private int remaining;
    public double this[int index] => history[(next + index) % Count];
    public bool Silent => remaining == 0;

    public void Push(float peak)
    {
        // Fast attack and a short release. Compress the display range for quiet passages.
        double level = float.IsFinite(peak) && peak > 0.0001f ? Math.Cbrt(Math.Min(1, peak)) : 0;
        double value = Math.Max(level, this[Count - 1] * 0.66);
        history[next] = value < 0.01 ? 0 : value;
        remaining = history[next] == 0 ? Math.Max(0, remaining - 1) : Count;
        next = (next + 1) % Count;
    }

    public void Clear()
    {
        Array.Clear(history);
        next = remaining = 0;
    }
}
