using System.Globalization;
using System.Numerics;

namespace Wvin.Core;

/// <summary>Read-only subset of Equalizer APO text. No includes, commands or plug-ins.</summary>
internal static class EqualizerText
{
    public static (CurvePoint[] Points, double? Preamp) Parse(string text)
    {
        double? preamp = null;
        CurvePoint[]? graphic = null;
        var filters = new List<Filter>();
        foreach (var row in text.Split('\n'))
        {
            string line = row.Split('#', 2)[0].Trim();
            if (line.Length == 0)
                continue;
            int colon = line.IndexOf(':');
            if (colon < 0)
                throw new FormatException("EQ 명령에 콜론이 필요합니다.");
            string key = line[..colon].Trim().ToUpperInvariant();
            string body = line[(colon + 1)..].Trim();
            if (key == "GRAPHICEQ" && graphic is null && filters.Count == 0)
            {
                graphic = [.. Curve.ParseGraphicEq(line).Points];
                if (graphic.Any(p => p.Db is < -40 or > 24))
                    throw new FormatException("GraphicEQ 범위는 −40 ~ +24 dB입니다.");
                continue;
            }
            string[] t = body.ToUpperInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (key == "PREAMP" && preamp is null && t is [_, "DB"])
                preamp = Number(t[0], -60, 6);
            else if (graphic is null && (key == "FILTER" ||
                (key.StartsWith("FILTER ", StringComparison.Ordinal) && int.TryParse(key[7..], out _))))
            {
                if (t is ["OFF", ..])
                    continue;
                if (filters.Count >= 64 || t is not ["ON", "PK" or "PEQ" or "LSC" or "HSC", "FC", _, "HZ", "GAIN", _, "DB", "Q", _])
                    throw new FormatException("PK, LSC, HSC 필터와 주파수, 게인, Q 값을 확인하세요.");
                filters.Add(new Filter(t[1], Number(t[3], 1, 22000), Number(t[6], -40, 24), Number(t[9], 0.01, 100)));
            }
            else
                throw new FormatException("지원하지 않는 EQ 명령 또는 중복 항목이 있습니다.");
        }
        if (graphic is not null)
            return (graphic, preamp);
        if (filters.Count == 0)
            throw new FormatException("GraphicEQ 또는 켜진 필터가 없습니다.");
        var bands = new CurvePoint[DspSettings.BandCount];
        for (int i = 0; i < bands.Length; i++)
        {
            double hz = DspSettings.BandHz(i);
            double db = filters.Sum(f => f.GainAt(hz));
            if (db is < -40 or > 24)
                throw new FormatException("필터를 합친 응답이 −40 ~ +24 dB를 벗어납니다.");
            bands[i] = new(hz, db);
        }
        return (bands, preamp);
    }

    private static double Number(string s, double min, double max) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && x >= min && x <= max
            ? x : throw new FormatException("EQ 파일에 잘못된 숫자가 있습니다.");

    // Evaluate the bilinear-transformed bell/shelf response on wvin's grid at 48 kHz.
    private readonly record struct Filter(string Kind, double Fc, double Gain, double Q)
    {
        public double GainAt(double hz)
        {
            double a = Math.Pow(10, Gain / 40);
            double w = Math.Tan(Math.PI * hz / 48000) / Math.Tan(Math.PI * Fc / 48000);
            var s = new Complex(0, w);
            var slope = Math.Sqrt(a) * s / Q;
            var h = Kind switch
            {
                "LSC" => a * (s * s + slope + a) / (a * s * s + slope + 1),
                "HSC" => a * (a * s * s + slope + 1) / (s * s + slope + a),
                _ => (s * s + s * a / Q + 1) / (s * s + s / (a * Q) + 1)
            };
            return 20 * Math.Log10(h.Magnitude);
        }
    }
}
