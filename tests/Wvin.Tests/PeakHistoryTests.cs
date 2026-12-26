using Wvin.Core;
using Xunit;

namespace Wvin.Tests;

public class PeakHistoryTests
{
    [Fact]
    public void AttackReleaseScrollAndSilence()
    {
        var peaks = new PeakHistory();
        Assert.True(peaks.Silent);
        peaks.Push(0.125f);
        Assert.Equal(0.5, peaks[PeakHistory.Count - 1], 5);
        peaks.Push(0);
        Assert.InRange(peaks[PeakHistory.Count - 1], 0.1, 0.49);
        for (int i = 2; i < PeakHistory.Count; i++) peaks.Push(0);
        Assert.Equal(0.5, peaks[0], 5);
        Assert.False(peaks.Silent);
        for (int i = 0; i < 16; i++) peaks.Push(0);
        Assert.True(peaks.Silent);
        Assert.All(Enumerable.Range(0, PeakHistory.Count), i => Assert.Equal(0, peaks[i]));
    }

    [Fact]
    public void ClampAndResetOnOutputChange()
    {
        var peaks = new PeakHistory();
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -2f, 0.000001f }) peaks.Push(bad);
        Assert.True(peaks.Silent);
        peaks.Push(7);
        Assert.Equal(1, peaks[PeakHistory.Count - 1]);
        peaks.Clear();
        peaks.Push(0);
        Assert.True(peaks.Silent);
        Assert.All(Enumerable.Range(0, PeakHistory.Count), i => Assert.Equal(0, peaks[i]));
    }
}
