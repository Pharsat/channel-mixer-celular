# Channel Mixer - Phone + PC Audio on One Headset 🎧📱➕💻

**Hear your phone and your PC audio at the same time on your headphones.** Channel Mixer is a lightweight, free and open-source app for **Windows 10/11**. It takes the sound coming into your PC's **Line In** port and plays it on any output you choose: Bluetooth headphones, USB wireless headset, gaming headset or speakers. The source can be an Android phone or iPhone connected with a **USB-C to 3.5 mm (aux) jack** cable.

> *Mix phone and PC audio* · *listen to your phone through your PC* · *combine two audio sources on Windows* · *Line In to Bluetooth headphones* · *a better "Listen to this device"*

---

## What is it for?

Say you are gaming or working on your PC with your headset on. You also want to hear music, a call, a video or notifications from your phone, **without taking off your headphones or switching devices**. Channel Mixer acts as the bridge:

```
 Phone ──(USB-C → 3.5 mm jack)──► PC Line In ──► Channel Mixer ──► Your headphones
                                                                    ▲
                                 Windows audio (games, Discord)  ───┘
```

Windows mixes both sources, so you hear them at once, each with its own volume.

## Features

- ✅ **Starts with Windows**: launches minimized in the system tray.
- ✅ **Detects when you plug in the cable**: as soon as Windows reports *Line In* as connected, streaming starts. If you unplug it, the app pauses and waits.
- ✅ **Works with any output**: Bluetooth headsets, USB-receiver wireless headsets (Logitech G733, HyperX, Razer, SteelSeries…), wired headphones or speakers.
- ✅ **Separate volume** for the phone audio.
- ✅ **Signal meter** to confirm that audio is arriving.
- ✅ **Low latency** with shared-mode WASAPI (no extra drivers or virtual audio cables).
- ✅ **Remembers your settings** (input, output and volume).
- ✅ **Private**: it records nothing to disk, never goes online and never changes your default audio device.
- ✅ Lightweight, ad-free interface (UI in Spanish).

## Requirements

| You need | Details |
|---|---|
| Windows 10 or 11 (64-bit) | |
| A PC with a **Line In** input | Usually the **blue** jack on the back panel (Realtek and similar sound cards). |
| A **USB-C (or Lightning) to 3.5 mm male jack** cable | The phone must output audio through that port. Some phones need an adapter with a built-in DAC. |
| [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) | Only if you build it yourself; the *Releases* download already includes it. |

## Installation

### Option 1: download the executable

1. Go to [**Releases**](../../releases/latest) and download `ChannelMixer-win-x64.zip`.
2. Unzip it into a folder, for example `%LOCALAPPDATA%\Programs\ChannelMixer`.
3. Run `ChannelMixer.exe`. To start it with Windows, tick **Iniciar con Windows** ("Start with Windows") in the window. You can also run `ChannelMixer.exe --install-startup`.

### Option 2: build from source

```powershell
git clone https://github.com/Pharsat/channel-mixer-celular.git
cd channel-mixer-celular
dotnet build -c Release
# or, for a self-contained executable:
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

## Usage

1. Plug the USB-C end into the phone and the 3.5 mm jack into **Line In** on the back of the PC. Do not use the headphone output (green) or the microphone input (pink).
2. If Realtek asks what you plugged in, choose **Line In**.
3. Play music on the phone at low volume and raise it gradually. Channel Mixer's **Señal de entrada** ("Input signal") meter should move.
4. Select the same headphones in both Windows and Channel Mixer. Windows mixes both sources; the app's slider only changes the phone volume.

Closing the window with the X keeps the app in the tray. From the tray icon you can open it, pause it or exit.

### Command-line options

| Argument | Action |
|---|---|
| `--tray` | Starts minimized in the tray (used by the automatic startup). |
| `--install-startup` | Registers automatic startup and exits. |
| `--diagnostico <file.txt>` | Writes the detected input/output devices and their state to the file. |

## Troubleshooting

| Problem | Solution |
|---|---|
| *"Esperando el cable en Line In"* ("Waiting for the cable on Line In") even though it is plugged in | Make sure the jack is in the blue port (Line In) and that the Realtek console assigns that port to **Line In**. |
| *"Habilita Line In en Sonido de Windows"* ("Enable Line In in Windows Sound") | Open **Windows Sound settings → More sound settings → Recording**, right-click *Line In* and choose **Enable**. |
| Line In shows as active but the meter does not move | The phone is not sending audio over USB-C. Try another cable or an adapter with a DAC, and raise the phone volume. |
| You hear a hum | That is ground-loop noise, common with analog connections. Lower the app volume and raise the phone volume, or unplug the phone charger. |
| You can't hear the PC audio | In Windows, select the same output you chose in Channel Mixer. |
| Your input is not in the list | Only *line-level* inputs are listed. Run `ChannelMixer.exe --diagnostico diag.txt` and check the file. |

## How does it work?

- It uses **WASAPI** (Windows Audio Session API) through [NAudio](https://github.com/naudio/NAudio) to capture the line input in shared mode and play it on the chosen output with a small buffer (~60 ms latency).
- Every 750 ms it checks the endpoint state (*Active*, *Unplugged* or *Disabled*). That is how it notices when you plug in or remove the cable and when the headset connects.
- It filters capture inputs by *form factor* = **LineLevel**, so microphones are never picked by mistake.
- Automatic startup is registered under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` and preferences under `HKCU\Software\ChannelMixerCelular`. No administrator rights required.

### Project structure

```
ChannelMixer.csproj   .NET 10 WinForms project + NAudio.Wasapi
Program.cs            Entry point, single instance, automatic startup, diagnostics
MixerForm.cs          Window, tray icon and connection detection
AudioRoute.cs         WASAPI capture → buffer → playback with volume control
```

## Uninstall

1. Untick **Iniciar con Windows** ("Start with Windows"), or delete the `ChannelMixerCelular` value under `HKCU\...\Run`.
2. Exit from the tray icon and delete the program folder.
3. Optional: delete the `HKCU\Software\ChannelMixerCelular` key.

## Contributing

Issues and pull requests are welcome! If this helped you, leave a ⭐ so more people can find it.

## License

[MIT](LICENSE) © Pharsat

---

*Keywords: phone audio to PC, listen to phone through PC headphones, line in to headphones, mix phone and PC audio, USB-C aux to PC, Windows line-in monitor, "Listen to this device" alternative, audio passthrough, Bluetooth headset, NAudio WASAPI, C# WinForms.*
