using Windows.Media.Audio;

namespace ChannelMixer;

/// <summary>Makes this PC act as a Bluetooth speaker (A2DP Sink) for one paired phone.</summary>
internal sealed class PhoneLink : IDisposable
{
    private const int RetryMilliseconds = 15000;
    private AudioPlaybackConnection? connection;
    private bool opening;
    private long retryAfter;
    private bool disposed;

    internal string Id { get; }
    internal string Name { get; set; }
    internal bool Enabled => connection is not null;
    internal bool Connected => connection?.State == AudioPlaybackConnectionState.Opened;
    internal string Status { get; private set; } = "Off";
    internal event Action<PhoneLink>? Changed;

    internal PhoneLink(string id, string name)
    {
        Id = id;
        Name = name;
    }

    public override string ToString() => $"{Name}  —  {(Connected ? "Connected" : Status)}";

    internal async Task EnableAsync()
    {
        if (connection is not null) return;
        var created = AudioPlaybackConnection.TryCreateFromId(Id);
        if (created is null)
        {
            SetStatus("Windows can't receive audio from this device.");
            return;
        }
        connection = created;
        created.StateChanged += (_, _) =>
        {
            if (!Connected) retryAfter = Environment.TickCount64 + RetryMilliseconds;
            SetStatus(Connected ? "Connected" : "Waiting for the phone");
        };
        try
        {
            await created.StartAsync();
            retryAfter = 0;
            SetStatus("Waiting for the phone");
        }
        catch (Exception e)
        {
            Disable();
            SetStatus($"Error: {e.Message}");
        }
    }

    /// <summary>Tries to open the audio link. The phone can also connect by itself after <see cref="EnableAsync"/>.</summary>
    internal async Task ConnectAsync(bool force = false)
    {
        var current = connection;
        if (current is null || opening || Connected) return;
        if (!force && Environment.TickCount64 < retryAfter) return;
        opening = true;
        SetStatus("Connecting…");
        try
        {
            var result = await current.OpenAsync();
            if (disposed || current != connection) return;
            SetStatus(result.Status switch
            {
                AudioPlaybackConnectionOpenResultStatus.Success => "Connected",
                AudioPlaybackConnectionOpenResultStatus.RequestTimedOut => "Out of range or phone Bluetooth is off",
                AudioPlaybackConnectionOpenResultStatus.DeniedBySystem => "Windows denied the connection",
                _ => $"Couldn't connect ({result.ExtendedError?.Message ?? "unknown error"})"
            });
        }
        catch (Exception e)
        {
            SetStatus($"Couldn't connect: {e.Message}");
        }
        finally
        {
            opening = false;
            retryAfter = Environment.TickCount64 + RetryMilliseconds;
        }
    }

    internal void Disable()
    {
        var previous = connection;
        connection = null;
        previous?.Dispose();
        SetStatus("Off");
    }

    private void SetStatus(string status)
    {
        if (disposed) return;
        Status = status;
        Changed?.Invoke(this);
    }

    public void Dispose()
    {
        disposed = true;
        var previous = connection;
        connection = null;
        previous?.Dispose();
    }
}
