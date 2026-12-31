using Microsoft.Win32;
using NAudio.CoreAudioApi;
using System.Diagnostics;

namespace ChannelMixer;

internal sealed class MixerForm : Form
{
    private readonly MMDeviceEnumerator devices = new();
    private readonly RegistryKey preferences = Registry.CurrentUser.CreateSubKey(@"Software\ChannelMixerCelular");
    private readonly ComboBox inputs = NewSelector();
    private readonly ComboBox outputs = NewSelector();
    private readonly TrackBar volume = new() { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Dock = DockStyle.Fill };
    private readonly ProgressBar signal = new() { Maximum = 100, Dock = DockStyle.Fill };
    private readonly Label status = new() { AutoSize = true, MaximumSize = new(500, 0) };
    private readonly CheckBox startup = new() { Text = "Iniciar con Windows", AutoSize = true };
    private readonly Button pause = new() { Text = "Pausar", AutoSize = true };
    private readonly NotifyIcon tray;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 750 };
    private string? inputId;
    private string? outputId;
    private AudioRoute? route;
    private bool updating;
    private bool paused;
    private bool exiting;
    private long retryAfter;

    internal MixerForm()
    {
        Text = Program.Title;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new(535, 363);
        MinimumSize = new(535, 400);
        StartPosition = FormStartPosition.CenterScreen;
        inputId = preferences.GetValue("Input") as string;
        outputId = preferences.GetValue("Output") as string;
        volume.Value = Math.Clamp((int?)preferences.GetValue("Volume") ?? 65, 0, 100);
        startup.Checked = Program.StartsAtLogin;
        inputs.AccessibleName = "Entrada de línea";
        outputs.AccessibleName = "Salida de Channel Mixer";
        volume.AccessibleName = "Volumen del celular";
        signal.AccessibleName = "Señal de entrada";

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(15), ColumnCount = 1, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label { Text = "Entrada de línea (celular)", AutoSize = true });
        layout.Controls.Add(inputs);
        layout.Controls.Add(new Label { Text = "Salida de Channel Mixer", AutoSize = true });
        layout.Controls.Add(outputs);
        layout.Controls.Add(new Label { Text = "Volumen del celular", AutoSize = true });
        layout.Controls.Add(volume);
        layout.Controls.Add(new Label { Text = "Señal de entrada", AutoSize = true });
        layout.Controls.Add(signal);
        layout.Controls.Add(startup);
        var settings = new Button { Text = "Sonido de Windows", AutoSize = true };
        settings.Click += (_, _) => Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true });
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([pause, settings]);
        layout.Controls.Add(buttons);
        layout.Controls.Add(status);
        Controls.Add(layout);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir Channel Mixer", null, (_, _) => OpenWindow());
        var pauseItem = menu.Items.Add("Pausar", null, (_, _) => TogglePause());
        menu.Opening += (_, _) => pauseItem.Text = pause.Text;
        menu.Items.Add("Salir", null, (_, _) => { exiting = true; Close(); });
        tray = new NotifyIcon { Text = Program.Title, Icon = SystemIcons.Application, ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => OpenWindow();

        inputs.SelectedIndexChanged += (_, _) => SelectEndpoint(inputs, ref inputId, "Input");
        outputs.SelectedIndexChanged += (_, _) => SelectEndpoint(outputs, ref outputId, "Output");
        volume.ValueChanged += (_, _) =>
        {
            preferences.SetValue("Volume", volume.Value);
            if (route is not null) route.Volume = volume.Value / 100f;
        };
        pause.Click += (_, _) => TogglePause();
        startup.CheckedChanged += (_, _) =>
        {
            if (updating) return;
            try { Program.SetStartup(startup.Checked); }
            catch (Exception e)
            {
                updating = true;
                startup.Checked = !startup.Checked;
                updating = false;
                MessageBox.Show(this, e.Message, "No se pudo cambiar el inicio automático");
            }
        };

        FormClosing += (_, e) =>
        {
            if (exiting || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            Hide();
        };
        timer.Tick += (_, _) => RefreshRoute();
        RefreshRoute();
        timer.Start();
    }

    private static ComboBox NewSelector() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };

    private void OpenWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void TogglePause()
    {
        paused = !paused;
        pause.Text = paused ? "Reanudar" : "Pausar";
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
            inputId ??= (lineInputs.FirstOrDefault(d => d.Name.Contains("Realtek", StringComparison.OrdinalIgnoreCase))
                         ?? lineInputs.FirstOrDefault())?.Id;
            outputId ??= (render.FirstOrDefault(d => d.Name.Contains("G733", StringComparison.OrdinalIgnoreCase))
                          ?? defaultOutput)?.Id;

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
                (true, _, _) => "En pausa. No se captura audio.",
                (_, DeviceState.Unplugged, _) => "Esperando el cable en Line In (entrada de línea trasera).",
                (_, DeviceState.Disabled, _) => "Habilita Line In en Sonido de Windows.",
                (_, not DeviceState.Active, _) => "No se encontró la entrada de línea seleccionada.",
                (_, _, not DeviceState.Active) => "Esperando la salida seleccionada. No se usará otra salida.",
                _ => null
            };
            if (waiting is not null)
            {
                StopRoute();
                status.Text = waiting;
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
                route = new AudioRoute(devices, input!.Id, output!.Id, volume.Value / 100f);
            }
            signal.Value = (int)(Math.Clamp(route.ReadPeak(), 0, 1) * 100);
            status.Text = defaultOutput?.Id == outputId
                ? "Ruta activa. Reproduce algo en el celular para ver la señal."
                : "Ruta activa. Selecciona esta misma salida en Windows para oír también el audio de la PC.";
        }
        catch (Exception e)
        {
            StopRoute();
            retryAfter = Environment.TickCount64 + 3000;
            status.Text = $"Error de audio. Reintentando: {e.Message}";
        }
    }

    private void StopRoute()
    {
        var previous = route;
        route = null;
        try { previous?.Dispose(); }
        catch (Exception e) { Debug.WriteLine(e); }
        signal.Value = 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            StopRoute();
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
            devices.Dispose();
            preferences.Dispose();
        }
        base.Dispose(disposing);
    }
}
