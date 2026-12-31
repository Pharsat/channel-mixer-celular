using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using System.Runtime.InteropServices;

namespace ChannelMixer;

internal static class Program
{
    internal const string Title = "Channel Mixer - Celular";
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupName = "ChannelMixerCelular";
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

    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--install-startup"])
        {
            SetStartup(true);
            return;
        }

        if (args is ["--diagnostico", var report])
        {
            using var devices = new MMDeviceEnumerator();
            File.WriteAllLines(report, [
                .. AudioDevices.Read(devices, DataFlow.Capture).Select(d => $"Entrada: {d.Name} | {d.State}"),
                .. AudioDevices.Read(devices, DataFlow.Render).Select(d => $"Salida: {d.Name} | {d.State}"),
                $"Salida predeterminada: {AudioDevices.DefaultOutput(devices)?.Name ?? "(ninguna)"}",
                $"Inicio automático: {StartsAtLogin}"
            ]);
            return;
        }

        ApplicationConfiguration.Initialize();
        using var instance = new Mutex(true, @"Local\ChannelMixerCelular", out bool first);
        if (!first)
        {
            if (args is not ["--tray"])
                MessageBox.Show("Channel Mixer ya está activo. Ábrelo desde su icono en la bandeja.",
                    Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var window = new MixerForm();
        using var context = new ApplicationContext();
        window.FormClosed += (_, _) => context.ExitThread();
        if (args is ["--tray"]) _ = window.Handle;
        else window.Show();
        Application.Run(context);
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
