using Wvin.Core;
using Xunit;

namespace Wvin.Tests;

public sealed class ProfileTests
{
    private static Profile Sample => DevicePresets.Apply(new Profile
    {
        Sliders = [1, 0, 0, -1, 0, 2, 0, 0, 0, 0], Balance = -0.32,
        AttenuationDb = 3.5, CeilingDb = -2.3, ReleaseMs = 165,
        EqualLoudness = true, FollowVolume = true, LoudnessStrength = 0.5
    }, DevicePresets.Buds);

    [Fact]
    public void EverySpeakerPresetIsDistinctBoundedAndKeepsUserControls()
    {
        var curves = new HashSet<string>();
        foreach (string name in DevicePresets.LaptopNames)
        {
            var p = DevicePresets.Apply(Sample, name);
            Assert.Equal(Sample.Sliders, p.Sliders);
            Assert.Equal(Sample.Balance, p.Balance);
            var curve = new Curve(p.Correction);
            Assert.Equal(0, curve.At(60));
            Assert.All(p.Correction, point => Assert.InRange(point.Db, -2, 2));
            Assert.True(curves.Add(string.Join(",", p.ToDsp().BandsDb)));
            Assert.Equal(name, ProfileExchange.ReadJson(ProfileExchange.Export(p)).Headphone);
        }
        Assert.True(curves.Count >= 44);
        Assert.True(new Curve(DevicePresets.Apply(Sample, DevicePresets.Book).Correction).At(160) > 0);
        Assert.True(new Curve(Sample.Correction).At(60) < 0);
    }

    [Fact]
    public void DoubleStrengthScalesOnlyThePresetAndPreservesHeadroom()
    {
        var p = Sample;
        var original = p.ToDsp(-20);
        var doubled = (p with { CorrectionStrength = 2 }).ToDsp(-20);
        var curve = new Curve(p.Correction);
        for (int i = 0; i < DspSettings.BandCount; i++)
            Assert.Equal(original.BandsDb[i] + curve.At(DspSettings.BandHz(i)), doubled.BandsDb[i], 8);
        Assert.Equal(-p.AttenuationDb, doubled.PreampDb + doubled.BandsDb.Max(), 8);
        Assert.Equal(original.LeftDb, doubled.LeftDb);
        Assert.Equal(original.RightDb, doubled.RightDb);
        Assert.Equal(1, DevicePresets.Apply(p with { CorrectionStrength = 2 }, DevicePresets.Book).CorrectionStrength);
    }

    [Fact]
    public void StrongCorrectionsStillRespectTheEngineLimits()
    {
        var p = new Profile { Correction = [new(20, -30), new(20000, 20)], CorrectionStrength = 2 };
        var dsp = p.ToDsp();
        Assert.Equal(-40, dsp.BandsDb[0]);
        Assert.Equal(24, dsp.BandsDb[^1]);
        Assert.Equal(-24, dsp.PreampDb);
    }

    [Fact]
    public void ExtendedStrengthSurvivesDeviceSwitchAndExport()
    {
        var manual = DevicePresets.Apply(Sample, DevicePresets.Book) with
        {
            CorrectionStrength = 1.5, Automatic = new(true, 2)
        };
        var directory = Directory.CreateTempSubdirectory("wvin-strength");
        try
        {
            var store = new ProfileStore(directory.FullName);
            string id = Guid.NewGuid().ToString("B");
            store.Save(id, manual);
            var saved = store.Load(id);
            Assert.Equal(1.5, saved.Resolve(null).CorrectionStrength);
            var detected = saved.Resolve(DevicePresets.Buds);
            Assert.Equal(2, detected.CorrectionStrength);
            var portable = ProfileExchange.ReadJson(ProfileExchange.Export(detected));
            Assert.Null(portable.Automatic);
            Assert.Equal(2, portable.CorrectionStrength);
            Assert.Equal(ConfigBlob.Write(detected.ToDsp()), ConfigBlob.Write(portable.ToDsp()));
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public void SearchFindsPresetsWithoutAnAutoEqConnection()
    {
        Assert.Equal(DevicePresets.Buds, Assert.Single(DevicePresets.Search("버즈 4 프로")));
        Assert.Equal(DevicePresets.Buds, Assert.Single(DevicePresets.Search("Buds 4 Pro")));
        Assert.Equal(DevicePresets.Book, Assert.Single(DevicePresets.Search("갤럭시북6 울트라")));
        Assert.Equal(2, DevicePresets.Search("그램 17").Count());
        Assert.Single(DevicePresets.Search("T14 gen5"));
        Assert.Empty(DevicePresets.Search("  "));
    }

    [Fact]
    public void JsonAndDeviceStoreRoundTripPreserveDsp()
    {
        var p = Sample;
        string text = ProfileExchange.Export(p);
        var imported = ProfileExchange.Import("preset.json", text, new Profile());
        Assert.Equal(text, ProfileExchange.Export(imported));
        Assert.Equal(ConfigBlob.Write(p.ToDsp(-19)), ConfigBlob.Write(imported.ToDsp(-19)));
        var directory = Directory.CreateTempSubdirectory("wvin-profiles");
        try
        {
            var store = new ProfileStore(directory.FullName);
            string id = Guid.NewGuid().ToString("B");
            store.Save(id, imported);
            Assert.Equal(text, ProfileExchange.Export(store.Load(id)));
            Assert.Equal(0, store.Load(Guid.NewGuid().ToString("B")).AttenuationDb);
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public void OldProfilesKeepThePreviousSound()
    {
        var old = ProfileExchange.ReadJson("{\"sliders\":[0,0,0,0,0,0,0,0,0,0],\"limiter\":true}");
        Assert.Equal(ConfigBlob.Write(new Profile().ToDsp()), ConfigBlob.Write(old.ToDsp()));
    }

    [Fact]
    public void AttenuationAndLimiterReachTheNativeBlob()
    {
        var p = Sample;
        var dsp = p.ToDsp(-25);
        Assert.Equal(-3.5, dsp.PreampDb + dsp.BandsDb.Max(), 5);
        Assert.Equal(-7.5, (p with { AutoPreamp = false, PreampDb = -4 }).ToDsp().PreampDb);
        var data = ConfigBlob.Write(dsp);
        Assert.Equal((float)dsp.PreampDb, BitConverter.ToSingle(data, 20));
        Assert.Equal(0, BitConverter.ToSingle(data, 24));
        Assert.True(BitConverter.ToSingle(data, 28) < 0);
        Assert.Equal(-2.3f, BitConverter.ToSingle(data, 32));
        Assert.Equal(165f, BitConverter.ToSingle(data, 36));
        Assert.Equal(1u, BitConverter.ToUInt32(ConfigBlob.Write((p with { Limiter = false }).ToDsp()), 16));
    }

    [Fact]
    public void LoudnessFollowsRelativeVolumeWithBoundedGain()
    {
        var p = new Profile { EqualLoudness = true, LoudnessStrength = 1, FollowVolume = true };
        var quiet = p.ToDsp(-50);
        Assert.All(p.ToDsp(0).BandsDb, g => Assert.Equal(0, g));
        Assert.Equal(9, quiet.BandsDb[0]);
        Assert.True(quiet.BandsDb[30] > p.ToDsp(-20).BandsDb[30]);
        Assert.InRange(quiet.BandsDb[71], -0.1, 0.1);
        Assert.True(quiet.BandsDb[117] > 1);
        Assert.Equal(quiet.BandsDb, (p with { FollowVolume = false }).ToDsp(0).BandsDb);
        Assert.All((p with { EqualLoudness = false }).ToDsp(-50).BandsDb, g => Assert.Equal(0, g));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TextExportDoesNotApplyTheCurveOrGainTwice(double strength)
    {
        var profile = Sample with { CorrectionStrength = strength };
        var expected = profile.ToDsp(-17);
        string text = ProfileExchange.ExportEq(expected);
        var imported = ProfileExchange.Import("sample.txt", text, profile);
        Assert.Equal(1, imported.CorrectionStrength);
        var actual = imported.ToDsp(-17);
        Assert.Equal(expected.PreampDb, actual.PreampDb, 5);
        Assert.Equal(expected.LeftDb, actual.LeftDb);
        Assert.Equal(expected.RightDb, actual.RightDb);
        Assert.Equal(expected.CeilingDb, actual.CeilingDb);
        for (int i = 0; i < expected.BandsDb.Length; i++)
            Assert.InRange(Math.Abs(expected.BandsDb[i] - actual.BandsDb[i]), 0, 1e-5);
    }

    [Fact]
    public void ParametricBellAndShelfMatchKnownGains()
    {
        var p = ProfileExchange.Import("my eq.txt",
            "Preamp: -6 dB\nFilter 1: ON PK Fc 1000 Hz Gain 6 dB Q 1\nFilter 2: OFF None", Sample);
        Assert.Equal(-6, p.PreampDb);
        Assert.InRange(new Curve(p.Correction).At(1000), 5.95, 6);
        var shelf = ProfileExchange.Import("shelf.txt",
            "Filter 1: ON LSC Fc 300 Hz Gain 3 dB Q 0.707\nFilter 2: ON HSC Fc 8000 Hz Gain -2 dB Q 0.707", Sample);
        Assert.InRange(shelf.Correction[0].Db, 2.98, 3.01);
        Assert.InRange(shelf.Correction[^1].Db, -2, -1.98);
    }

    [Theory]
    [InlineData("bad.txt","Include: remote.txt")]
    [InlineData("bad.txt","Preamp: +10 dB\nGraphicEQ: 20 0")]
    [InlineData("bad.txt","Filter 1: ON PK Fc 500 Hz Gain 3 dB Q 0")]
    [InlineData("bad.txt","GraphicEQ: 20 0; 100 NaN")]
    [InlineData("bad.txt","GraphicEQ: 20 0; 100 1,5")]
    [InlineData("bad.txt","GraphicEQ: 20 1\nGraphicEQ: 100 -1")]
    [InlineData("bad.json","{}")]
    [InlineData("bad.json","{\"sliders\":null}")]
    [InlineData("bad.json","{\"sliders\":[0,0,0,0,0,0,0,0,0,0],\"correctionStrength\":2.01}")]
    [InlineData("bad.json","{\"sliders\":[0,0,0,0,0,0,0,0,0,0],\"automatic\":{\"enabled\":true,\"strength\":2.01}}")]
    [InlineData("bad.json","{\"sliders\":[0,0,0,0,0,0,0,0,0,0],\"loudnessStrength\":1.01}")]
    [InlineData("bad.json","{\"sliders\":[0,0,0,0,0,0,0,0,0,0],\"attenuationDb\":-1}")]
    [InlineData("bad.json","{\"sliders\":[0,0,0,0,0,0,0,0,0,0],\"correction\":[{\"hz\":0,\"db\":5}]}")]
    public void MalformedProfilesAreRejected(string path, string text) =>
        Assert.Throws<FormatException>(() => ProfileExchange.Import(path, text, Sample));
}
