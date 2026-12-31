using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace ChannelMixer;

internal sealed class AudioRoute : IDisposable
{
    private readonly MMDevice input;
    private readonly MMDevice output;
    private readonly CancellationTokenSource cancellation = new();
    private AudioClient? capture;
    private EventWaitHandle? framesReady;
    private Thread? captureThread;
    private WasapiOut? playback;
    private VolumeSampleProvider? gain;
    private float peak;
    private string? error;

    internal string InputId { get; }
    internal string OutputId { get; }
    internal string? Error => Volatile.Read(ref error);
    internal float ReadPeak() => Interlocked.Exchange(ref peak, 0f);
    internal float Volume { set { if (gain is not null) gain.Volume = value; } }

    internal AudioRoute(MMDeviceEnumerator devices, string inputId, string outputId, float volume)
    {
        InputId = inputId;
        OutputId = outputId;
        input = devices.GetDevice(inputId);
        try { output = devices.GetDevice(outputId); }
        catch { input.Dispose(); throw; }

        try
        {
            capture = input.AudioClient;
            var mix = capture.MixFormat;
            var format = WaveFormat.CreateIeeeFloatWaveFormat(mix.SampleRate, mix.Channels);
            capture.Initialize(AudioClientShareMode.Shared,
                AudioClientStreamFlags.EventCallback | AudioClientStreamFlags.AutoConvertPcm |
                AudioClientStreamFlags.SrcDefaultQuality, 0, 0, format, Guid.Empty);
            framesReady = new EventWaitHandle(false, EventResetMode.AutoReset);
            capture.SetEventHandle(framesReady.SafeWaitHandle.DangerousGetHandle());

            var buffer = new BufferedWaveProvider(format)
            {
                BufferDuration = TimeSpan.FromMilliseconds(240),
                DiscardOnBufferOverflow = true
            };
            gain = new VolumeSampleProvider(buffer.ToSampleProvider()) { Volume = volume };
            playback = new WasapiOut(output, AudioClientShareMode.Shared, true, 60);
            playback.PlaybackStopped += (_, e) => ReportStop(e.Exception, "Se detuvo la salida.");
            playback.Init(gain.ToWaveProvider());
            var reader = new Thread(() => Capture(capture, framesReady, buffer)) { IsBackground = true };
            reader.Start();
            captureThread = reader;
            playback.Play();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Capture(AudioClient client, EventWaitHandle ready, BufferedWaveProvider buffer)
    {
        try
        {
            var source = client.AudioCaptureClient;
            int block = buffer.WaveFormat.BlockAlign;
            var packet = new byte[client.BufferSize * block];
            WaitHandle[] events = [cancellation.Token.WaitHandle, ready];
            client.Start();
            while (WaitHandle.WaitAny(events) == 1)
            {
                while (!cancellation.IsCancellationRequested && source.GetNextPacketSize() > 0)
                {
                    var data = source.GetBuffer(out int frames, out var flags);
                    int bytes = frames * block;
                    try
                    {
                        if ((flags & AudioClientBufferFlags.Silent) != 0) Array.Clear(packet, 0, bytes);
                        else Marshal.Copy(data, packet, 0, bytes);
                    }
                    finally { source.ReleaseBuffer(frames); }
                    buffer.AddSamples(packet, 0, bytes);

                    float max = 0;
                    foreach (float sample in MemoryMarshal.Cast<byte, float>(packet.AsSpan(0, bytes)))
                        if (float.IsFinite(sample)) max = Math.Max(max, Math.Abs(sample));
                    float previous;
                    do { previous = Volatile.Read(ref peak); }
                    while (previous < max && Interlocked.CompareExchange(ref peak, max, previous) != previous);
                }
            }
        }
        catch (Exception e) { ReportStop(e, "Se detuvo la entrada."); }
        finally
        {
            try { client.Stop(); }
            catch (Exception e) { ReportStop(e, "Se detuvo la entrada."); }
        }
    }

    private void ReportStop(Exception? cause, string message) =>
        Volatile.Write(ref error, cause is null ? message : $"{message} {cause.Message}");

    public void Dispose()
    {
        cancellation.Cancel();
        try { playback?.Dispose(); }
        finally
        {
            try
            {
                captureThread?.Join();
                capture?.Dispose();
            }
            finally
            {
                framesReady?.Dispose();
                cancellation.Dispose();
                output.Dispose();
                input.Dispose();
            }
        }
    }
}
