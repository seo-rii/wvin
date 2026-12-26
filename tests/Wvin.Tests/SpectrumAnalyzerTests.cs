using Wvin.Core;
using Xunit;

namespace Wvin.Tests;

public class SpectrumAnalyzerTests
{
    [Fact]
    public void EachSpectrumColumnBelongsToExactlyOneSlider()
    {
        var levels = new float[SpectrumAnalyzer.BandCount];
        for (int band = 0; band < levels.Length; band++)
        {
            levels[band] = 0.8f;
            for (int slider = 0; slider < Profile.SliderHz.Length; slider++)
            {
                Assert.Equal(Profile.SliderHz[slider], SpectrumAnalyzer.Frequency(slider * 5));
                float expected = (band + 2) / 5 == slider ? 0.8f : 0;
                Assert.Equal(expected, SpectrumAnalyzer.SliderLevel(levels, slider));
            }
            levels[band] = 0;
        }
    }

    [Theory]
    [InlineData(48000, 125, 10)]
    [InlineData(44100, 1000, 25)]
    [InlineData(96000, 8000, 40)]
    [InlineData(48000, 16000, 45)]
    public void OppositePhaseStereoFindsTone(int rate, int hz, int expected)
    {
        var analyzer = new SpectrumAnalyzer(rate);
        var levels = new float[SpectrumAnalyzer.BandCount];
        for (int i = 0; i < rate / 4; i++)
        {
            float v = (float)(0.5 * Math.Sin(Math.Tau * hz * i / rate));
            analyzer.Push(v, -v);
        }
        analyzer.Analyze(levels);
        Assert.Equal(expected, Array.IndexOf(levels, levels.Max()));
        Assert.InRange(levels[expected], 0.87f, 0.93f);
        Assert.Equal(hz, SpectrumAnalyzer.Frequency(expected), 4);
        analyzer.Clear();
        analyzer.Analyze(levels);
        Assert.All(levels, v => Assert.Equal(0, v));
    }

    [Fact]
    public void DifferentTonesInEachChannelAndQuietAfterWrap()
    {
        var analyzer = new SpectrumAnalyzer(48000);
        var levels = new float[SpectrumAnalyzer.BandCount];
        for (int i = 0; i < 9000; i++)
            analyzer.Push((float)Math.Sin(Math.Tau * i / 96), (float)Math.Sin(Math.Tau * i / 12));
        analyzer.Analyze(levels);
        Assert.True(levels[20] > 0.9 && levels[35] > 0.9);
        Assert.True(levels[27] < 0.1);
        for (int i = 0; i < 4096; i++) analyzer.Push(0, 0);
        analyzer.Analyze(levels);
        Assert.All(levels, v => Assert.Equal(0, v));
    }

    [Fact]
    public void InvalidSamplesAndAboveNyquistStayDark()
    {
        var analyzer = new SpectrumAnalyzer(16000);
        var levels = new float[SpectrumAnalyzer.BandCount];
        for (int i = 0; i < 4096; i++) analyzer.Push(float.NaN, float.PositiveInfinity);
        analyzer.Analyze(levels);
        Assert.All(levels, v => Assert.Equal(0, v));
        analyzer.Push(1, 1);
        analyzer.Analyze(levels);
        Assert.Equal(0, levels[^1]);
    }
}
