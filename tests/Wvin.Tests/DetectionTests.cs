using Wvin.Core;
using Xunit;

namespace Wvin.Tests;

public class DetectionTests
{
    [Fact]
    public void CompleteProductNamesResolveUnambiguously()
    {
        foreach (string name in DevicePresets.LaptopNames)
            Assert.Equal(name, DevicePresets.DetectLaptop(name.Split(' ')[0], name));
    }

    [Theory]
    [InlineData("SAMSUNG ELECTRONICS CO., LTD.", "Galaxy Book6 Ultra - PAMC", DevicePresets.Book)]
    [InlineData("Samsung", "NT960UJH-XD72Y", DevicePresets.Book)]
    [InlineData("Samsung", "NP960QHA-KG1UK", "Samsung Galaxy Book5 Pro 360")]
    [InlineData("LG Electronics", "17Z90TL-A.AA78G", "LG gram 17 · 17Z90TL")]
    [InlineData("ASUSTeK COMPUTER INC.", "ASUS Zenbook UX3405MA_UX3405MA", "ASUS Zenbook 14 OLED · UX3405MA")]
    [InlineData("Microsoft Corporation", "Surface_Laptop_7th_Edition_2036", "Microsoft Surface Laptop 7 · 13.8″")]
    [InlineData("Microsoft", "Surface_Laptop_13_8in_8th_Ed_Snapdragon_2138", "Microsoft Surface Laptop 8 · 13.8″")]
    [InlineData("Microsoft", "Surface Laptop, 7th Edition", null)]
    [InlineData("Samsung", "Galaxy Book6 Pro", null)]
    [InlineData("LG", "gram 17", null)]
    [InlineData("Lenovo", "NT960UJH-XD72Y", null)]
    [InlineData("Samsung", "NP960QHA NT960QGK", null)]
    public void RecognizesSpecificSmbiosValues(string maker, string product, string? expected) =>
        Assert.Equal(expected, DevicePresets.DetectLaptop(maker, product));

    [Theory]
    [InlineData("스피커", "SOUNDWIRE", 1, DevicePresets.Book)]
    [InlineData("Speakers", "INTELAUDIO", 1, DevicePresets.Book)]
    [InlineData("Speakers", "HDAUDIO", 1, DevicePresets.Book)]
    [InlineData("Monitor", "HDAUDIO", 9, null)]
    [InlineData("Headphones", "HDAUDIO", 3, null)]
    [InlineData("스피커", "USB", 1, null)]
    [InlineData("Speakers", "SWD", 1, null)]
    [InlineData("Speakers", "", 1, null)]
    [InlineData("헤드폰 (Owner's Buds4 Pro)", "BTHLE", 3, DevicePresets.Buds)]
    [InlineData("Headphones (Galaxy Buds 4 Pro Stereo)", "BTHENUM", 3, DevicePresets.Buds)]
    [InlineData("갤럭시 버즈4 프로", "BTHHFENUM", 5, DevicePresets.Buds)]
    [InlineData("SM-R640", "BTHLE", 3, DevicePresets.Buds)]
    [InlineData("Buds4 Pro", "USB", 3, null)]
    [InlineData("Galaxy Buds4", "BTHLE", 3, null)]
    [InlineData("Buds3 Pro", "BTHLE", 3, null)]
    [InlineData("Buds4 Pro2", "BTHLE", 3, null)]
    public void MatchesOnlyTheIntendedOutput(string name, string bus, int form, string? expected) =>
        Assert.Equal(expected, DevicePresets.DetectOutput(DevicePresets.Book, name, bus, form));

    [Fact]
    public void AutomaticCurveLeavesManualPresetAndOtherAdjustmentsIntact()
    {
        var stored = new Profile
        {
            Headphone = "Samsung Galaxy Buds3 Pro", Correction = [new(50, 2)], CorrectionStrength = 0.4,
            AttenuationDb = 1.5, Balance = 0.2, Limiter = false, Enabled = false,
            Sliders = [0, 1, 0, -2, 0, 0, 0, 0, 0, 0]
        };
        Assert.Equal(1, stored.Resolve(DevicePresets.Buds).CorrectionStrength);
        var automatic = stored with { Automatic = new(true, 0.65) };
        var active = automatic.Resolve(DevicePresets.Buds);
        Assert.Equal(DevicePresets.Buds, active.Headphone);
        Assert.Equal(0.65, active.CorrectionStrength);
        Assert.Equal(stored.Sliders, active.Sliders);
        Assert.Equal(stored.AttenuationDb, active.AttenuationDb);
        Assert.Equal(stored.Balance, active.Balance);
        Assert.False(active.Enabled);
        Assert.False(active.Limiter);
        var manual = automatic with { Automatic = new(false, 0.65) };
        Assert.Same(manual, manual.Resolve(DevicePresets.Buds));
        Assert.Equal(stored.Headphone, manual.Headphone);
        Assert.Equal(0.4, manual.CorrectionStrength);
        Assert.Same(automatic, automatic.Resolve(null));
        var portable = ProfileExchange.ReadJson(ProfileExchange.Export(active));
        Assert.Null(portable.Automatic);
        Assert.Equal(active.Correction, portable.Correction);
        Assert.Equal(active.CorrectionStrength, portable.CorrectionStrength);
    }

    [Fact]
    public void OptOutAndAutomaticStrengthSurviveRestart()
    {
        var directory = Directory.CreateTempSubdirectory("wvin-detect");
        try
        {
            string id = Guid.NewGuid().ToString("B");
            var store = new ProfileStore(directory.FullName);
            store.Save(id, new Profile { Automatic = new(false, 0.55) });
            var saved = store.Load(id);
            Assert.Null(saved.Resolve(DevicePresets.Book).Headphone);
            Assert.Equal(0.55, saved.Automatic!.Strength);
            Assert.Equal(DevicePresets.Book, store.Load(Guid.NewGuid().ToString("B")).Resolve(DevicePresets.Book).Headphone);
        }
        finally { directory.Delete(true); }
    }
}
