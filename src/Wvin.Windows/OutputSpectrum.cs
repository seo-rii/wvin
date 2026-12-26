using System.Runtime.InteropServices;
using Wvin.Core;

namespace Wvin.Windows;

public sealed partial class AudioDevices
{
    /// <summary>WASAPI shared loopback for one render endpoint. Only band heights leave the worker.</summary>
    public sealed class OutputSpectrum : IDisposable
    {
        private readonly object gate = new();
        private readonly float[] levels = new float[SpectrumAnalyzer.BandCount];
        private readonly CancellationTokenSource stop = new();
        private readonly Task worker;
        private int disposed;
        private bool unavailable;

        public OutputSpectrum(string outputId) => worker = Task.Run(() => Run(outputId, stop.Token));

        public bool Read(Span<float> destination)
        {
            lock (gate)
            {
                levels.CopyTo(destination);
                return !unavailable;
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            stop.Cancel();
            // Never block a WinUI transition waiting for a slow Bluetooth driver.
            _ = worker.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
        }

        private void Run(string id, CancellationToken cancel)
        {
            try { Capture(id, cancel); }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or
                InvalidCastException or NotSupportedException or ArgumentException or InvalidOperationException)
            {
                lock (gate) unavailable = true;
            }
            finally { lock (gate) Array.Clear(levels); }
        }

        private void Capture(string id, CancellationToken cancel)
        {
            const int shared = 0, loopback = 0x20000;
            IMMDeviceEnumerator? enumerator = null;
            IMMDevice? endpoint = null;
            IAudioClient? client = null;
            IAudioCaptureClient? capture = null;
            nint format = 0;
            bool started = false;
            SpectrumAnalyzer? analyzer = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                enumerator.GetDevice(id, out endpoint);
                endpoint.Activate(typeof(IAudioClient).GUID, 23, 0, out var obj);
                client = (IAudioClient)obj;
                client.GetMixFormat(out format);
                var mix = MixFormat.Decode(format);
                analyzer = new SpectrumAnalyzer(mix.Rate);
                if (cancel.IsCancellationRequested) return;
                client.Initialize(shared, loopback, 1_000_000, 0, format, 0);
                client.GetService(typeof(IAudioCaptureClient).GUID, out capture);
                client.Start();
                started = true;
                Span<float> frame = stackalloc float[SpectrumAnalyzer.BandCount];
                bool quiet = true;
                long lastPacket = 0;
                while (!cancel.WaitHandle.WaitOne(20))
                {
                    bool changed = false;
                    while (!cancel.IsCancellationRequested)
                    {
                        capture.GetNextPacketSize(out uint available);
                        if (available == 0) break;
                        capture.GetBuffer(out nint data, out uint count, out uint flags, 0, 0);
                        try
                        {
                            if ((flags & 1) != 0) analyzer.Clear(); // discontinuity
                            mix.Append(analyzer, data, count, (flags & 2) != 0);
                            lastPacket = Environment.TickCount64;
                            changed = true;
                        }
                        finally { capture.ReleaseBuffer(count); }
                    }

                    if (changed)
                    {
                        analyzer.Analyze(frame);
                        quiet = false;
                    }
                    else
                    {
                        // Some drivers stop sending packets completely when playback stops.
                        if (quiet || Environment.TickCount64 - lastPacket < 90) continue;
                        analyzer.Clear();
                        frame.Clear();
                        quiet = true;
                    }
                    lock (gate) frame.CopyTo(levels);
                }
            }
            finally
            {
                analyzer?.Clear();
                if (started) client!.Stop();
                if (capture is not null) Marshal.ReleaseComObject(capture);
                if (client is not null) Marshal.ReleaseComObject(client);
                if (format != 0) Marshal.FreeCoTaskMem(format);
                if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
                if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
            }
        }
    }

    private readonly record struct MixFormat(int Rate, int Channels, int Bytes, bool Float)
    {
        public static MixFormat Decode(nint format)
        {
            // WAVEFORMATEXTENSIBLE embeds the PCM/IEEE float subtype at byte 24.
            int tag = Marshal.ReadInt16(format);
            if (tag == -2 && Marshal.ReadInt16(format, 16) >= 22) tag = Marshal.ReadInt16(format, 24);
            int channels = Marshal.ReadInt16(format, 2);
            int rate = Marshal.ReadInt32(format, 4);
            int bits = Marshal.ReadInt16(format, 14);
            if (channels is < 1 or > 32 || rate < 8000 || Marshal.ReadInt16(format, 12) != channels * (bits / 8) ||
                !((tag == 3 && bits == 32) || (tag == 1 && bits is 16 or 24 or 32)))
                throw new NotSupportedException("Unsupported render mix format.");
            return new(rate, channels, bits / 8, tag == 3);
        }

        public unsafe void Append(SpectrumAnalyzer analyzer, nint buffer, uint frames, bool silent)
        {
            byte* data = (byte*)buffer;
            for (uint i = 0; i < frames; i++)
            {
                float left = 0, right = 0;
                if (!silent && buffer != 0)
                {
                    for (int c = 0; c < Channels; c++, data += Bytes)
                    {
                        float value = Float ? *(float*)data : Bytes switch
                        {
                            2 => *(short*)data / 32768f,
                            3 => (data[0] << 8 | data[1] << 16 | data[2] << 24) / 2147483648f,
                            _ => *(int*)data / 2147483648f
                        };
                        if (c % 2 == 0) left += value;
                        else right += value;
                    }
                }
                analyzer.Push(left, Channels == 1 ? left : right);
            }
        }
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioClient
    {
        void Initialize(int mode, int flags, long duration, long period, nint format, nint session);
        void GetBufferSize(out uint frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out uint frames);
        void IsFormatSupported(int mode, nint format, nint closest);
        void GetMixFormat(out nint format);
        void GetDevicePeriod(out long normal, out long minimum);
        void Start();
        [PreserveSig] int Stop();
        void Reset();
        void SetEventHandle(nint handle);
        void GetService(in Guid iid, out IAudioCaptureClient capture);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioCaptureClient
    {
        void GetBuffer(out nint data, out uint frames, out uint flags, nint position, nint time);
        void ReleaseBuffer(uint frames);
        void GetNextPacketSize(out uint frames);
    }
}
