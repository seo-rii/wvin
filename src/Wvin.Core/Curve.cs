using System.Globalization;

namespace Wvin.Core;

/// <summary>Gain over frequency, interpolated on a log-frequency axis and held flat outside its points.</summary>
public sealed class Curve
{
    public static readonly Curve Flat = new([new(20, 0), new(20000, 0)]);

    private readonly CurvePoint[] points;

    public Curve(IEnumerable<CurvePoint> source)
    {
        points = [.. source.OrderBy(p => p.Hz)];
        if (points.Length == 0 || points.Any(p => !(p.Hz > 0) || !double.IsFinite(p.Hz) || !double.IsFinite(p.Db)))
            throw new FormatException("A curve needs finite points above 0 Hz.");
    }

    public IReadOnlyList<CurvePoint> Points => points;

    public double At(double hz)
    {
        if (hz <= points[0].Hz)
            return points[0].Db;
        for (int i = 1; i < points.Length; i++)
        {
            var (low, high) = (points[i - 1], points[i]);
            if (hz > high.Hz)
                continue;
            double mix = high.Hz > low.Hz ? Math.Log(hz / low.Hz) / Math.Log(high.Hz / low.Hz) : 1;
            return low.Db + (high.Db - low.Db) * mix;
        }
        return points[^1].Db;
    }

    /// <summary>Reads the "GraphicEQ: 20 -1.2; 21 -1.1; ..." line that AutoEq and many tools export.</summary>
    public static Curve ParseGraphicEq(string text)
    {
        const string prefix = "GraphicEQ:";
        string line = text.Split('\n').Select(l => l.Trim())
            .FirstOrDefault(l => l.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            ?? throw new FormatException("No GraphicEQ line was found.");
        return new Curve(line[prefix.Length..]
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(pair =>
            {
                string[] parts = pair.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 ||
                    !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var hz) ||
                    !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var db))
                    throw new FormatException("GraphicEQ의 주파수와 게인을 확인하세요. 소수점에는 마침표를 사용하세요.");
                return new CurvePoint(hz, db);
            }));
    }
}

public readonly record struct CurvePoint(double Hz, double Db);
