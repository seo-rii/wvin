using System.Buffers.Binary;

namespace Wvin.Core;

/// <summary>Writes the binary contract defined in native/dsp/config.h.</summary>
public static class ConfigBlob
{
    public const int Size = 40 + 4 * DspSettings.BandCount;

    public static byte[] Write(DspSettings s)
    {
        if (s.BandsDb.Length != DspSettings.BandCount)
            throw new ArgumentException($"Expected {DspSettings.BandCount} bands.", nameof(s));
        var blob = new byte[Size];
        void U32(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(at), value);
        void F32(int at, double value) => BinaryPrimitives.WriteSingleLittleEndian(blob.AsSpan(at), (float)value);
        U32(0, 0x4E495657);
        U32(4, 1);
        U32(8, Size);
        U32(16, (s.Enabled ? 1u : 0) | (s.Limiter ? 2u : 0));
        F32(20, s.PreampDb);
        F32(24, s.LeftDb);
        F32(28, s.RightDb);
        F32(32, s.CeilingDb);
        F32(36, s.ReleaseMs);
        for (int i = 0; i < s.BandsDb.Length; i++)
            F32(40 + 4 * i, s.BandsDb[i]);
        U32(12, Crc32(blob.AsSpan(16)));
        return blob;
    }

    public static uint Crc(ReadOnlySpan<byte> blob) => BinaryPrimitives.ReadUInt32LittleEndian(blob[12..]);

    public static uint Crc32(ReadOnlySpan<byte> data)
    {
        uint crc = ~0u;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1)));
        }
        return ~crc;
    }
}
