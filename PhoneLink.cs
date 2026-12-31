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
    private bool wasConnected;

    internal string Id { get; }
    internal string Name { get; set; }
    internal bool Enabled => connection is not null;
    internal bool Connected => connection?.State == AudioPlaybackConnectionState.Opened;
    internal string Status { get; private set; } = "Off";

    /// <summary>
    /// Set after the link dropped or the phone reappeared. A connection reopened right after the phone
    /// comes back can report Opened while no audio flows, so it gets refreshed once it settles.
    /// </summary>
    internal bool Recovering { get; set; }
    internal bool Refreshing { get; private set; }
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
            if (created != connection) return;
            if (Connected) wasConnected = true;
            else
            {
                if (wasConnected) Recovering = true;
                wasConnected = false;
                retryAfter = Environment.TickCount64 + RetryMilliseconds;
            }
            Program.Log($"{Name}: state {created.State}{(Recovering ? " (recovering)" : "")}");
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
            Program.Log($"{Name}: start failed: {e.Message}");
            Disable();
            SetStatus($"Error: {e.Message}");
        }
    }

    /// <summary>Replaces the connection with a fresh one and reopens it.</summary>
    internal async Task RefreshAsync()
    {
        if (disposed || Refreshing) return;
        Program.Log($"{Name}: refreshing connection");
        Refreshing = true;
        try
        {
            Recovering = false;
            wasConnected = false;
            var previous = connection;
            connection = null;
            previous?.Dispose();
            await Task.Delay(1000);
            if (disposed) return;
            await EnableAsync();
            if (Enabled) await ConnectAsync(force: true);
        }
        finally
        {
            Refreshing = false;
            if (!disposed) Changed?.Invoke(this);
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
            Program.Log($"{Name}: open {result.Status}{(Recovering ? " (recovering)" : "")}");
            if (result.Status == AudioPlaybackConnectionOpenResultStatus.Success) wasConnected = true;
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
            Program.Log($"{Name}: open failed: {e.Message}");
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
