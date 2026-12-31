using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using System.Runtime.InteropServices;
using Windows.Devices.Enumeration;
using Windows.Media.Audio;

namespace ChannelMixer;

internal static class Program
{
    internal const string Title = "Channel Mixer";
    internal const string SettingsKey = @"Software\ChannelMixerCelular";
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupName = "ChannelMixerCelular";
    internal static string Version => Application.ProductVersion;
    internal static string StartupCommand => $"\"{Environment.ProcessPath}\" --tray";
    internal static bool StartsAtLogin
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupKey);
            return (string?)key?.GetValue(StartupName) == StartupCommand;
        }
    }

    internal static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(StartupKey);
        if (enabled) key.SetValue(StartupName, StartupCommand);
        else key.DeleteValue(StartupName, false);
    }

    internal static Icon AppIcon { get; } =
        Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;

    internal static string LogPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChannelMixer", "channelmixer.log");
    private static readonly Lock logLock = new();

    /// <summary>Appends a line to a small rolling log used to diagnose connection problems.</summary>
    internal static void Log(string message)
    {
        try
        {
            lock (logLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                var file = new FileInfo(LogPath);
                if (file.Exists && file.Length > 512 * 1024)
                    File.Move(LogPath, LogPath + ".old", overwrite: true);
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--install-startup"])
        {
            SetStartup(true);
            return;
        }

        if (args is ["--diagnostics", var report])
        {
            WriteDiagnostics(report);
            return;
        }

        ApplicationConfiguration.Initialize();
        using var instance = new Mutex(true, @"Local\ChannelMixerCelular", out bool first);
        if (!first)
        {
            if (args is not ["--tray"])
                MessageBox.Show("Channel Mixer is already running. Open it from its icon in the system tray.",
                    Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var window = new MixerForm();
        using var context = new ApplicationContext();
        Log($"Channel Mixer {Version} started");
        window.FormClosed += (_, _) => context.ExitThread();
        if (args is ["--tray"]) _ = window.Handle;
        else window.Show();
        Application.Run(context);
    }

    private static void WriteDiagnostics(string report)
    {
        using var devices = new MMDeviceEnumerator();
        var phones = DeviceInformation.FindAllAsync(AudioPlaybackConnection.GetDeviceSelector())
            .AsTask().GetAwaiter().GetResult();
        File.WriteAllLines(report, [
            $"Channel Mixer {Version}",
            .. AudioDevices.Read(devices, DataFlow.Capture).Select(d => $"Line input: {d.Name} | {d.State}"),
            .. AudioDevices.Read(devices, DataFlow.Render).Select(d => $"Output: {d.Name} | {d.State}"),
            $"Default output: {AudioDevices.DefaultOutput(devices)?.Name ?? "(none)"}",
            $"Bluetooth A2DP Sink available: {Windows.Foundation.Metadata.ApiInformation.IsTypePresent("Windows.Media.Audio.AudioPlaybackConnection")}",
            $"Paired phones that can stream audio: {phones.Count}",
            .. phones.Select(p => $"Phone: {p.Name}"),
            $"Start with Windows: {StartsAtLogin}"
        ]);
    }
}

internal sealed record Endpoint(string Id, string Name, DeviceState State)
{
    public override string ToString() => Name;
}

internal static class AudioDevices
{
    private static readonly PropertyKey FormFactor =
        new(new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"), 0);

    internal static Endpoint[] Read(MMDeviceEnumerator devices, DataFlow flow)
    {
        var result = new List<Endpoint>();
        const DeviceState visible = DeviceState.Active | DeviceState.Disabled | DeviceState.Unplugged;
        foreach (var device in devices.EnumerateAudioEndPoints(flow, visible))
        {
            using (device)
            {
                try
                {
                    // Only line-level capture endpoints (form factor 2), so microphones are never picked.
                    if (flow == DataFlow.Capture && device.Properties[FormFactor]?.Value is not 2u and not 2)
                        continue;

                    result.Add(new Endpoint(device.ID, device.FriendlyName, device.State));
                }
                catch (COMException e) when ((uint)e.HResult == 0xE000020B || (uint)e.HResult == 0x88890004)
                {
                    // Endpoint removed or invalidated while reading its properties.
                }
            }
        }
        return result.OrderBy(d => d.Name).ThenBy(d => d.Id).ToArray();
    }

    internal static Endpoint? DefaultOutput(MMDeviceEnumerator devices)
    {
        if (!devices.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) return null;
        using var output = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return new Endpoint(output.ID, output.FriendlyName, output.State);
    }
}
