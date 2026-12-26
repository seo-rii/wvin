namespace Wvin.Core;

/// <summary>Gentle starting curves designed for wvin. See docs/presets.md for sources and scope.</summary>
public static partial class DevicePresets
{
    public const string Buds = "Galaxy Buds4 Pro";
    public const string Book = "Samsung Galaxy Book6 Ultra";

    // Broad, deliberately conservative voicings, not raw measurements or inverse filters.
    private readonly record struct Speaker(double CenterHz, double Bass, double Mids, double Highs, params string[] Aliases)
    {
        public CurvePoint[] Curve() =>
        [
            new(20, 0), new(90, 0), new(CenterHz * 0.78, Bass * 0.6), new(CenterHz, Bass),
            new(CenterHz * 1.35, Bass * 0.65), new(450, 0), new(950, Mids), new(1800, Mids * 0.6),
            new(2700, 0), new(6000, Highs), new(11000, Highs * 0.6), new(16000, 0), new(20000, 0)
        ];
    }

    private static readonly Dictionary<string, Speaker> Laptops = new()
    {
        [Book] = new(160, 1.5, 0, 0, "960UJH"),
        ["Samsung Galaxy Book5 Pro 14 · 940XHA"] = new(215, 2, -0.9, 0, "940XHA", "Galaxy Book5 Pro 14"),
        ["Samsung Galaxy Book4 Pro 16"] = new(195, 1.8, 0, 0, "960XGK"),
        ["Samsung Galaxy Book5 Pro 360"] = new(175, 1.6, 0, 0, "960QHA"),
        ["Samsung Galaxy Book4 Pro 360"] = new(175, 1.3, 0, 0, "960QGK"),
        ["LG gram Pro 16 · 16Z90TS"] = new(180, 0, -1.2, 1.2, "16Z90TS"),
        ["LG gram 14 · 14Z90Q"] = new(245, 1.9, 0, 0.8, "14Z90Q"),
        ["LG gram 17 · 17Z90TL"] = new(180, 1.6, 0, 0, "17Z90TL"),
        ["LG gram 17 · 17Z90S"] = new(190, 1.3, -0.7, 0, "17Z90S"),
        ["LG gram Pro 2-in-1 · 16T90SP"] = new(180, 0, -1.4, 0, "16T90SP"),
        ["Acer Nitro 5 · AN515-46"] = new(235, 1.8, 0, 0, "AN515-46"),
        ["Acer Swift Go 14 AI"] = new(225, 2, -0.9, 0),
        ["ASUS ROG Zephyrus G14 · GA403WW"] = new(180, 0, 0, 0.9, "GA403WW"),
        ["ASUS TUF Gaming A15 · FA507UV"] = new(195, 0.9, -1, 0, "FA507UV"),
        ["ASUS Vivobook S 14 OLED · S5406SA"] = new(245, 1.6, 0, 0, "S5406SA"),
        ["ASUS Zenbook 14 OLED · UM3406HA"] = new(240, 1.7, 0, 0, "UM3406HA"),
        ["ASUS Zenbook 14 OLED · UX3405MA"] = new(185, 1.6, 0, 0, "UX3405MA"),
        ["ASUS Zenbook A14 · UX3407QA"] = new(250, 1.5, 0, 0, "UX3407QA"),
        ["ASUS Zenbook A14 · UX3704NA"] = new(225, 1.9, 0, 0, "UX3704NA"),
        ["Dell 16 Premium · DA16250"] = new(170, 1.4, 0, 0, "DA16250"),
        ["Dell Inspiron 16 2-in-1 · 7640"] = new(205, 1.5, 0, 0, "Inspiron 16 7640", "Inspiron 7640 2-in-1"),
        ["Dell XPS 13 · 9350 (2024)"] = new(185, 1.6, -0.8, -0.7),
        ["Dell XPS 15 · 9530 RTX 4070"] = new(180, 0, 0, 0, "XPS 15 9530"),
        ["HP EliteBook 845 G10"] = new(240, 1.8, 0, 0),
        ["HP EliteBook X G1i 14 AI"] = new(205, 1.8, 0, 0, "EliteBook X G1i 14"),
        ["HP Envy x360 16 · 16-ad0097nr"] = new(185, 1, 0, 0, "16-ad0097nr"),
        ["HP OMEN 16 · 16-wf000"] = new(225, 1.7, 0, 0, "OMEN by HP Gaming Laptop 16-wf0", "OMEN 16-wf0"),
        ["HP OmniBook 7 Aero · 13-bg1077nr"] = new(230, 1.7, -0.8, 0, "13-bg1077nr"),
        ["HP OmniBook Ultra 14"] = new(190, 1.7, 0, 0),
        ["HP OmniBook X 14"] = new(260, 1.4, 0, 0),
        ["Lenovo IdeaPad Pro 5 · 14AHP9"] = new(230, 1.8, 0, 0, "14AHP9"),
        ["Lenovo Legion Pro 5 · 16IAX10 RTX 5070"] = new(255, 1.5, -0.8, 0, "Legion Pro 5 16IAX10"),
        ["Lenovo LOQ · 15IRX9"] = new(200, 1.6, 0, -0.8, "LOQ 15IRX9"),
        ["Lenovo ThinkPad T14 Gen 5 · AMD"] = new(220, 1.8, -0.8, 0, "21MC00", "ThinkPad T14 Gen 5 AMD"),
        ["Lenovo ThinkPad T1g Gen 8"] = new(190, 1.6, 0, 0, "21TD00"),
        ["Lenovo ThinkPad X1 Carbon Gen 13"] = new(195, 1.7, -1, 0, "21NX00"),
        ["Lenovo Yoga 7 2-in-1 · 16IML9"] = new(205, 1.7, 0, 0, "Yoga 7 2-in-1 16IML9"),
        ["Lenovo Yoga Pro 9i 16 · RTX 5070"] = new(165, 1.3, 0, 1, "Yoga Pro 9i 16 RTX 5070"),
        ["Lenovo Yoga Slim 7i Pro · 14IAP G7"] = new(240, 1.9, 0, 0, "Yoga Slim 7 Pro 14IAP7"),
        ["Microsoft Surface Laptop 7 · 13.8″"] = new(215, 1.9, 0, 0, "Surface Laptop 7th Edition 2036", "Surface Laptop 7th Edition For Business 2036", "Surface Laptop 7th Edition With Intel For Business 2107"),
        ["Microsoft Surface Laptop 8 · 13.8″"] = new(210, 1.8, 0, 0, "Surface Laptop 13.8in 8th Ed", "Surface Laptop for Business 13.8in 8th Ed"),
        ["MSI Prestige 13 AI+ · A3MG"] = new(230, 2, -1, -0.7, "Prestige 13 AI+ A3MG"),
        ["MSI Summit A16 AI+ · A3HMTG"] = new(220, 1.9, -0.9, 0, "Summit A16 AI+ A3HMTG"),
        ["Razer Blade 14 · 2025"] = new(185, 1.6, -1.3, 0, "RZ09-0530"),
    };

    public static IReadOnlyCollection<string> LaptopNames => Laptops.Keys;

    public static IEnumerable<string> Search(string query)
    {
        static string Key(string value) => string.Concat(value.Where(char.IsLetterOrDigit)).ToLowerInvariant()
            .Replace("갤럭시", "galaxy").Replace("삼성", "samsung").Replace("버즈", "buds")
            .Replace("북", "book").Replace("프로", "pro").Replace("울트라", "ultra")
            .Replace("그램", "gram").Replace("씽크패드", "thinkpad").Replace("젠북", "zenbook")
            .Replace("서피스", "surface").Replace("레노버", "lenovo").Replace("아수스", "asus");

        var words = query.Split(' ').Select(Key).Where(w => w.Length > 0).ToArray();
        if (words.Length == 0)
            yield break;
        foreach (string model in LaptopNames.Prepend(Buds))
        {
            string key = Key(model == Buds ? "Samsung " + model : model);
            if (words.All(w => key.Contains(w, StringComparison.Ordinal)))
                yield return model;
        }
    }

    public static Profile Apply(Profile current, string model) => current with
    {
        Headphone = model,
        CorrectionStrength = 1,
        Correction = model switch
        {
            Buds => [new(20, -2.5), new(60, -2.5), new(125, -1.7), new(250, -0.6), new(500, 0),
                     new(2000, 0), new(4000, 0.3), new(6500, 1.2), new(9000, 0.7), new(12500, 0), new(20000, 0)],
            _ when Laptops.TryGetValue(model, out var speaker) => speaker.Curve(),
            _ => throw new ArgumentException("Unknown preset.", nameof(model))
        }
    };
}
