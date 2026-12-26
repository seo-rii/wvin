using Wvin.Core;
using Xunit;

namespace Wvin.Tests;

public sealed class CoreTests
{
    private const string Endpoint = "{0.0.0.00000000}.{11111111-2222-3333-4444-555555555555}";

    [Fact]
    public void CurveInterpolatesOnLogAxis()
    {
        var curve = Curve.ParseGraphicEq("# note\r\nGraphicEQ: 100 0; 400 -6.0; 1000 2\r\n");
        Assert.Equal(-3, curve.At(200), 6);
        Assert.Equal(0, curve.At(10));
        Assert.Equal(2, curve.At(20000));
    }

    [Theory]
    [InlineData("")]
    [InlineData("GraphicEQ:")]
    [InlineData("GraphicEQ: 20 1; 30")]
    [InlineData("GraphicEQ: 0 1")]
    [InlineData("GraphicEQ: 20 NaN")]
    public void CurveRejectsBadText(string text) => Assert.Throws<FormatException>(() => Curve.ParseGraphicEq(text));

    [Fact]
    public void ProfileCombinesCorrectionSlidersAndHeadroom()
    {
        var sliders = new double[10];
        sliders[5] = 4; // 1 kHz
        var dsp = new Profile { Correction = [new(20, 6), new(20000, 6)], CorrectionStrength = 0.5, Sliders = sliders }.ToDsp();
        Assert.Equal(7, dsp.BandsDb.Max(), 1);
        Assert.Equal(-dsp.BandsDb.Max(), dsp.PreampDb);
        Assert.Equal(3, dsp.BandsDb[0], 6);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0.5, -6.02, 0)]
    [InlineData(-1, 0, -60)]
    public void BalanceOnlyLowersTheFarSide(double balance, double left, double right)
    {
        var dsp = new Profile { Balance = balance }.ToDsp();
        Assert.Equal(left, dsp.LeftDb, 2);
        Assert.Equal(right, dsp.RightDb, 2);
    }

    [Fact]
    public void StoreAndBackendRoundTrip()
    {
        string directory = Directory.CreateTempSubdirectory("wvin").FullName;
        try
        {
            var store = new ProfileStore(directory);
            store.Save(Endpoint, new Profile { Headphone = "Test", Balance = 0.25, Correction = [new(20, 1)] });
            var loaded = store.Load(Endpoint);
            Assert.Equal(("Test", 0.25, new CurvePoint(20, 1)), (loaded.Headphone, loaded.Balance, loaded.Correction[0]));

            string file = Path.Combine(directory, "{11111111-2222-3333-4444-555555555555}.json");
            File.WriteAllText(file, "{broken");
            Assert.Null(store.Load(Endpoint).Headphone);
            Assert.True(File.Exists(file + ".bad"));

            var backend = new ApoBackend(directory);
            Assert.Null(backend.GetStatus(Endpoint));
            backend.Apply(Endpoint, loaded.ToDsp());
            var blob = File.ReadAllBytes(Path.ChangeExtension(file, ".wvin"));
            Assert.Equal(ConfigBlob.Size, blob.Length);
            // The exact line the native module writes.
            File.WriteAllText(Path.ChangeExtension(file, ".status"),
                "{\"active\":true,\"pid\":256,\"sampleRate\":48000,\"channels\":2,\"crc\":1303563048}\n");
            Assert.Equal(new EngineStatus(true, 256, 48000, 2, 1303563048), backend.GetStatus(Endpoint));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void EndpointKeyCannotEscapeItsFolder() =>
        Assert.Throws<ArgumentException>(() => Ids.EndpointKey(@"{0.0.0.00000000}.{..\..\evil}"));

    [Fact]
    public void CrcMatchesNativeVector() => Assert.Equal(0xCBF43926, ConfigBlob.Crc32("123456789"u8));

    // The native tests parse the same file, which pins the format on both sides.
    [Fact]
    public void BlobMatchesSharedFixture()
    {
        var bands = Enumerable.Range(0, DspSettings.BandCount).Select(i => i * 0.125 - 8).ToArray();
        byte[] blob = ConfigBlob.Write(new DspSettings(true, true, -3, -1, -2, bands));
        string fixture = Path.Combine(AppContext.BaseDirectory, "config-v1.bin");
        if (Environment.GetEnvironmentVariable("WVIN_WRITE_FIXTURE") is { } path)
            File.WriteAllBytes(path, blob);
        else
            Assert.Equal(File.ReadAllBytes(fixture), blob);
    }

    [Fact]
    public void CatalogParsesAndRanks()
    {
        var list = HeadphoneCatalog.Parse("""
            # Recommended Results
            - [1MORE Aero (ANC Off)](./Lab/GRAS%20in-ear/1MORE%20Aero%20(ANC%20Off))
            - [Not Aero Like](./Lab/x/Not%20Aero%20Like)
            - [Aero](./Lab/x/Aero)
            """);
        Assert.Equal("Lab/GRAS%20in-ear/1MORE%20Aero%20(ANC%20Off)", list[0].Path);
        Assert.Equal(["Aero", "Not Aero Like", "1MORE Aero (ANC Off)"],
            HeadphoneCatalog.Search(list, "aero").Select(h => h.Name));
        Assert.Single(HeadphoneCatalog.Search(list, "anc 1more"));
    }
}
