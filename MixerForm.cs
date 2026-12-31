using Microsoft.Win32;
using NAudio.CoreAudioApi;
using System.Diagnostics;
using Windows.Devices.Enumeration;
using Windows.Media.Audio;

namespace ChannelMixer;

internal sealed class MixerForm : Form
{
    private readonly MMDeviceEnumerator devices = new();
    private readonly RegistryKey preferences = Registry.CurrentUser.CreateSubKey(Program.SettingsKey);
    private readonly NotifyIcon tray;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 750 };
    private readonly CheckBox startup = new() { Text = "Start with Windows", AutoSize = true };
    private readonly TrackBar volume = new() { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Dock = DockStyle.Fill };
    private readonly Label volumeHint = NewHint();
    private bool updating;
    private bool exiting;
    private int ticks;

    // Cable (Line In)
    private readonly ComboBox inputs = NewSelector();
    private readonly ComboBox outputs = NewSelector();
    private readonly ProgressBar signal = new() { Maximum = 100, Dock = DockStyle.Fill, Height = 14 };
    private readonly Button pause = new() { Text = "Pause cable", AutoSize = true };
    private readonly Label cableStatus = NewStatus();
    private string? inputId;
    private string? outputId;
    private AudioRoute? route;
    private bool paused;
    private long retryAfter;

    // Bluetooth
    private readonly CheckedListBox phones = new() { Dock = DockStyle.Fill, Height = 80, CheckOnClick = true, IntegralHeight = false };
    private readonly Label phoneStatus = NewStatus();
    private readonly Dictionary<string, PhoneLink> links = [];
    private readonly HashSet<string> announced = [];
    private DeviceWatcher? watcher;
    private bool enumerated;

    internal MixerForm()
    {
        Text = $"{Program.Title} {Program.Version}";
        Icon = Program.AppIcon;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new(560, 640);
        MinimumSize = new(560, 480);
        StartPosition = FormStartPosition.CenterScreen;
        inputId = preferences.GetValue("Input") as string;
        outputId = preferences.GetValue("Output") as string;
        volume.Value = Math.Clamp((int?)preferences.GetValue("Volume") ?? 80, 0, 100);
        startup.Checked = Program.StartsAtLogin;
        inputs.AccessibleName = "Line input";
        outputs.AccessibleName = "Cable output";
        signal.AccessibleName = "Cable input signal";
        phones.AccessibleName = "Paired phones";
        volume.AccessibleName = "Phone volume";

        var cableButtons = Row(pause);
        var cable = Section("Cable  (USB-C → 3.5 mm jack into Line In)",
            Caption("Line input"), inputs,
            Caption("Play on"), outputs,
            Caption("Input signal"), signal,
            cableButtons, cableStatus);

        var connect = new Button { Text = "Connect now", AutoSize = true };
        var pair = new Button { Text = "Pair a phone…", AutoSize = true };
        var bluetooth = Section("Bluetooth  (no cable)",
            Caption("Paired phones (checked = auto-connect)"), phones,
            Row(connect, pair), phoneStatus);

        var sound = new Button { Text = "Windows sound settings", AutoSize = true };
        var general = Section("General",
            Caption("Phone volume (cable and Bluetooth)"), volume, volumeHint,
            startup, Row(sound));

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(12), ColumnCount = 1, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.AddRange([cable, bluetooth, general]);
        Controls.Add(layout);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Channel Mixer", null, (_, _) => OpenWindow());
        var pauseItem = menu.Items.Add(pause.Text, null, (_, _) => TogglePause());
        menu.Items.Add("Connect phone (Bluetooth)", null, (_, _) => ConnectPhones(force: true));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => { exiting = true; Close(); });
        menu.Opening += (_, _) => pauseItem.Text = pause.Text;
        tray = new NotifyIcon { Text = Program.Title, Icon = Program.AppIcon, ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => OpenWindow();

        inputs.SelectedIndexChanged += (_, _) => SelectEndpoint(inputs, ref inputId, "Input");
        outputs.SelectedIndexChanged += (_, _) => SelectEndpoint(outputs, ref outputId, "Output");
        pause.Click += (_, _) => TogglePause();
        connect.Click += (_, _) => ConnectPhones(force: true);
        pair.Click += (_, _) => OpenSettings("ms-settings:bluetooth");
        sound.Click += (_, _) => OpenSettings("ms-settings:sound");
        phones.ItemCheck += (_, e) =>
        {
            if (updating || phones.Items[e.Index] is not PhoneLink link) return;
            bool enable = e.NewValue == CheckState.Checked;
            SaveDisabled(link.Id, !enable);
            if (enable) _ = EnableAsync(link);
            else link.Disable();
        };
        volume.ValueChanged += (_, _) =>
        {
            preferences.SetValue("Volume", volume.Value);
            ApplyVolume();
        };
        startup.CheckedChanged += (_, _) =>
        {
            if (updating) return;
            try { Program.SetStartup(startup.Checked); }
            catch (Exception e)
            {
                updating = true;
                startup.Checked = !startup.Checked;
                updating = false;
                MessageBox.Show(this, e.Message, "Couldn't change automatic startup");
            }
        };
        FormClosing += (_, e) =>
        {
            if (exiting || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            Hide();
        };
        timer.Tick += (_, _) =>
        {
            RefreshRoute();
            if (++ticks % 3 != 0) return;
            ConnectPhones(force: false);
            ApplyVolume();
        };

        _ = Handle;
        StartWatcher();
        RefreshRoute();
        UpdatePhoneStatus();
        ApplyVolume();
        timer.Start();
    }

    private static ComboBox NewSelector() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private static Label NewStatus() => new() { AutoSize = true, MaximumSize = new(500, 0), Margin = new(3, 6, 3, 3) };
    private static Label NewHint() => new() { AutoSize = true, ForeColor = SystemColors.GrayText };
    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new(3, 6, 3, 0) };

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new(0, 4, 0, 0) };
        row.Controls.AddRange(controls);
        return row;
    }

    private static GroupBox Section(string title, params Control[] controls)
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true, Padding = new(4) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.Controls.AddRange(controls);
        var group = new GroupBox { Text = title, Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new(3, 3, 3, 9) };
        group.Controls.Add(table);
        return group;
    }

    private static void OpenSettings(string uri) =>
        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });

    private void OpenWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void OnUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(action); }
        catch (InvalidOperationException) { }
    }

    private void UpdateTray()
    {
        var phone = links.Values.FirstOrDefault(l => l.Connected);
        string text = (route, phone) switch
        {
            (not null, not null) => "Channel Mixer: cable + Bluetooth",
            (not null, null) => "Channel Mixer: cable active",
            (null, not null) => $"Channel Mixer: {phone.Name}",
            _ => Program.Title
        };
        tray.Text = text.Length <= 63 ? text : text[..63];
    }

    // ───────────── Cable (Line In) ─────────────

    private void TogglePause()
    {
        paused = !paused;
        pause.Text = paused ? "Resume cable" : "Pause cable";
        retryAfter = 0;
        RefreshRoute();
    }

    private void SelectEndpoint(ComboBox selector, ref string? id, string setting)
    {
        if (updating || selector.SelectedItem is not Endpoint endpoint) return;
        id = endpoint.Id;
        preferences.SetValue(setting, id);
        retryAfter = 0;
        RefreshRoute();
    }

    private static void ShowEndpoints(ComboBox selector, Endpoint[] endpoints, string? id)
    {
        if (!selector.Items.Cast<Endpoint>().SequenceEqual(endpoints))
        {
            selector.Items.Clear();
            selector.Items.AddRange(endpoints);
        }
        if ((selector.SelectedItem as Endpoint)?.Id != id)
            selector.SelectedIndex = Array.FindIndex(endpoints, d => d.Id == id);
    }

    private void RefreshRoute()
    {
        try
        {
            var lineInputs = AudioDevices.Read(devices, DataFlow.Capture);
            var render = AudioDevices.Read(devices, DataFlow.Render)
                .Where(d => d.State == DeviceState.Active || d.Id == outputId).ToArray();
            var defaultOutput = AudioDevices.DefaultOutput(devices);
            inputId ??= lineInputs.FirstOrDefault()?.Id;
            outputId ??= defaultOutput?.Id;

            updating = true;
            try
            {
                if (!inputs.DroppedDown) ShowEndpoints(inputs, lineInputs, inputId);
                if (!outputs.DroppedDown) ShowEndpoints(outputs, render, outputId);
            }
            finally { updating = false; }

            var input = lineInputs.FirstOrDefault(d => d.Id == inputId);
            var output = render.FirstOrDefault(d => d.Id == outputId);
            string? waiting = (paused, input?.State, output?.State) switch
            {
                (true, _, _) => "Paused. No audio is captured.",
                (_, DeviceState.Unplugged, _) => "Waiting for the cable on Line In (rear blue jack).",
                (_, DeviceState.Disabled, _) => "Line In is disabled. Enable it in Windows sound settings.",
                (_, not DeviceState.Active, _) => "No line input found. Use Bluetooth instead.",
                (_, _, not DeviceState.Active) => "Waiting for the selected output. No other output will be used.",
                _ => null
            };
            if (waiting is not null)
            {
                StopRoute();
                cableStatus.Text = waiting;
                retryAfter = 0;
                return;
            }

            if (route is not null && (route.InputId != inputId || route.OutputId != outputId))
                StopRoute();
            if (route?.Error is string error)
                throw new InvalidOperationException(error);
            if (route is null)
            {
                if (Environment.TickCount64 < retryAfter) return;
                route = new AudioRoute(devices, input!.Id, output!.Id);
                UpdateTray();
                ApplyVolume();
            }
            signal.Value = (int)(Math.Clamp(route.ReadPeak(), 0, 1) * 100);
            cableStatus.Text = defaultOutput?.Id == outputId
                ? "Cable active. Play something on the phone to see the signal."
                : "Cable active. Select this same output in Windows to also hear your PC audio.";
        }
        catch (Exception e)
        {
            StopRoute();
            retryAfter = Environment.TickCount64 + 3000;
            cableStatus.Text = $"Audio error. Retrying: {e.Message}";
        }
    }

    private void StopRoute()
    {
        var previous = route;
        route = null;
        try { previous?.Dispose(); }
        catch (Exception e) { Debug.WriteLine(e); }
        signal.Value = 0;
        if (previous is not null) UpdateTray();
    }

    // ───────────── Bluetooth (A2DP Sink) ─────────────

    private void StartWatcher()
    {
        var created = DeviceInformation.CreateWatcher(AudioPlaybackConnection.GetDeviceSelector());
        created.Added += (_, info) => OnUi(() => AddPhone(info.Id, info.Name));
        created.Updated += (_, update) => OnUi(() =>
        {
            if (links.TryGetValue(update.Id, out var link) &&
                update.Properties.TryGetValue("System.ItemNameDisplay", out var name) && name is string text)
            {
                link.Name = text;
                RefreshPhoneList();
            }
        });
        created.Removed += (_, update) => OnUi(() => RemovePhone(update.Id));
        created.EnumerationCompleted += (_, _) => OnUi(() => { enumerated = true; UpdatePhoneStatus(); });
        created.Stopped += (_, _) => OnUi(() =>
        {
            if (exiting || created != watcher) return;
            phoneStatus.Text = "Bluetooth stopped. Retrying…";
            Task.Delay(5000).ContinueWith(_ => OnUi(() =>
            {
                if (!exiting && created == watcher) StartWatcher();
            }));
        });
        watcher = created;
        created.Start();
    }

    private void AddPhone(string id, string name)
    {
        if (links.ContainsKey(id)) return;
        // A phone that reappears after startup (e.g. Bluetooth was turned off) needs the post-reconnect refresh.
        var link = new PhoneLink(id, name) { Recovering = enumerated };
        link.Changed += changed => OnUi(() => OnPhoneChanged(changed));
        links[id] = link;
        Program.Log($"{name}: found{(enumerated ? " (reappeared)" : "")}");
        bool enabled = !LoadDisabled().Contains(id);
        updating = true;
        try { phones.Items.Add(link, enabled); }
        finally { updating = false; }
        if (enabled) _ = EnableAsync(link);
        UpdatePhoneStatus();
    }

    private void RemovePhone(string id)
    {
        if (!links.Remove(id, out var link)) return;
        Program.Log($"{link.Name}: removed");
        phones.Items.Remove(link);
        link.Dispose();
        UpdatePhoneStatus();
    }

    private static async Task EnableAsync(PhoneLink link)
    {
        await link.EnableAsync();
        if (link.Enabled) await link.ConnectAsync(force: true);
    }

    private void ConnectPhones(bool force)
    {
        if (force)
        {
            // "Connect now" on a connected phone rebuilds its link, which restores silent connections.
            var connected = links.Values.Where(l => l.Connected).ToArray();
            foreach (var link in connected) _ = link.RefreshAsync();
            if (connected.Length > 0) return;
        }
        // Only one phone streams at a time; each link backs off between attempts on its own.
        if (links.Values.Any(l => l.Connected || l.Refreshing)) return;
        foreach (var link in links.Values.Where(l => l.Enabled).ToArray())
            _ = link.ConnectAsync(force);
    }

    private const int RefreshDelayMilliseconds = 6000;
    private readonly HashSet<string> refreshScheduled = [];

    private void OnPhoneChanged(PhoneLink link)
    {
        if (!links.ContainsKey(link.Id)) return;
        if (link.Connected && announced.Add(link.Id))
            tray.ShowBalloonTip(3000, Program.Title, $"{link.Name} connected. Its audio is mixed with your PC audio.", ToolTipIcon.Info);
        else if (!link.Connected && !link.Refreshing) announced.Remove(link.Id);

        // After the phone comes back from a drop, rebuild the link once it has settled so audio really flows.
        if (link.Connected && link.Recovering && refreshScheduled.Add(link.Id))
        {
            Program.Log($"{link.Name}: reconnected after a drop, refreshing in {RefreshDelayMilliseconds / 1000} s");
            Task.Delay(RefreshDelayMilliseconds).ContinueWith(_ => OnUi(() =>
            {
                refreshScheduled.Remove(link.Id);
                if (links.ContainsKey(link.Id) && link.Recovering) _ = link.RefreshAsync();
            }));
        }
        RefreshPhoneList();
        ApplyVolume();
        UpdatePhoneStatus();
    }

    private void RefreshPhoneList()
    {
        // Re-assigning each item makes the list redraw its ToString() text.
        updating = true;
        try
        {
            for (int i = 0; i < phones.Items.Count; i++) phones.Items[i] = phones.Items[i];
        }
        finally { updating = false; }
    }

    private void UpdatePhoneStatus()
    {
        var connected = links.Values.FirstOrDefault(l => l.Connected);
        phoneStatus.Text = connected is not null
            ? $"Receiving audio from {connected.Name}. It plays on the Windows default output, mixed with your PC audio."
            : !enumerated ? "Looking for paired phones…"
            : links.Count == 0 ? "No paired phones. Click \"Pair a phone…\" and come back here."
            : !links.Values.Any(l => l.Enabled) ? "Check a phone to connect it."
            : "Waiting for the phone. Turn on its Bluetooth or pick this PC as its audio output.";
        UpdateTray();
    }

    private HashSet<string> LoadDisabled() =>
        [.. preferences.GetValue("DisabledPhones") as string[] ?? []];

    private void SaveDisabled(string id, bool disabled)
    {
        var list = LoadDisabled();
        if (disabled) list.Add(id); else list.Remove(id);
        preferences.SetValue("DisabledPhones", list.ToArray(), RegistryValueKind.MultiString);
    }

    // ───────────── Shared volume ─────────────

    /// <summary>
    /// Cable playback runs in this process's audio session. Received Bluetooth audio is played by the
    /// Windows audio service in a session named after the phone's "A2DP SNK" endpoint. Setting the volume
    /// of just those sessions controls the phone audio without touching other apps.
    /// </summary>
    private bool IsPhoneSession(AudioSessionControl session)
    {
        if (session.GetProcessID == (uint)Environment.ProcessId) return true;
        string name = session.DisplayName ?? "";
        return name.Contains("A2DP SNK", StringComparison.OrdinalIgnoreCase) ||
               links.Values.Any(l => l.Connected && name.Contains(l.Name, StringComparison.OrdinalIgnoreCase));
    }

    private void ApplyVolume()
    {
        bool found = false;
        try
        {
            foreach (var device in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (device)
                {
                    var manager = device.AudioSessionManager;
                    manager.RefreshSessions();
                    var sessions = manager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var session = sessions[i];
                        if (!IsPhoneSession(session)) continue;
                        float target = volume.Value / 100f;
                        if (Math.Abs(session.SimpleAudioVolume.Volume - target) > 0.001f)
                            session.SimpleAudioVolume.Volume = target;
                        found = true;
                    }
                }
            }
        }
        catch (Exception e) { Debug.WriteLine(e); }
        volumeHint.Text = found ? "" : "Applied as soon as phone audio starts playing.";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            exiting = true;
            timer.Dispose();
            StopRoute();
            var current = watcher;
            watcher = null;
            if (current is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted })
                current.Stop();
            foreach (var link in links.Values) link.Dispose();
            links.Clear();
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
            devices.Dispose();
            preferences.Dispose();
        }
        base.Dispose(disposing);
    }
}
