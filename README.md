<p align="center">
  <img src="assets/icon.png" width="128" alt="Channel Mixer icon">
</p>

<h1 align="center">Channel Mixer</h1>
<p align="center"><b>Hear your phone and your PC at the same time on one headset — over Bluetooth or a cable.</b></p>

<p align="center">
  <a href="../../releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/Pharsat/channel-mixer-celular"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-green"></a>
</p>

Channel Mixer is a lightweight, free and open-source **Windows 10/11** tray app that **mixes your phone's audio with your PC audio**. The mixed audio plays on any headset: Bluetooth headphones, USB wireless gaming headset or speakers. It works two ways:

- **📶 Bluetooth (no cable):** your PC becomes a **Bluetooth speaker (A2DP Sink)** for your Android phone or iPhone. Music, videos and notifications from the phone play on your PC headset.
- **🔌 Cable:** plug the phone into the PC's **Line In** jack with a **USB-C to 3.5 mm aux cable** for the lowest latency.

Either way, Windows mixes the phone audio with your games, Discord, music and so on. You never have to take off your headset or switch devices.

> *Mix phone and PC audio* · *listen to your phone through your PC* · *use your PC as a Bluetooth speaker* · *A2DP sink for Windows 11* · *Line In to Bluetooth headphones* · *a better "Listen to this device"*

---

## How it works

```
 Phone ──(Bluetooth A2DP)─────────────────┐
                                          ├──► Channel Mixer ──► Your headset
 Phone ──(USB-C → 3.5 mm)──► PC Line In ──┘          ▲
                                                     │
                      Windows audio (games, Discord) ┘
```

## Features

- ✅ **Bluetooth audio receiver**: receives your phone's audio over Bluetooth A2DP, with no extra hardware or drivers.
- ✅ **Auto-connect**: reconnects to your paired phones by itself when they are in range, and shows a notification when one connects.
- ✅ **Line In cable mode**: detects when you plug in the cable and starts streaming immediately. If you unplug it, the app waits.
- ✅ **One phone volume slider** for both modes, separate from the PC volume.
- ✅ **Signal meter** for the cable input.
- ✅ **Starts with Windows** and lives in the system tray.
- ✅ **Works with any output**: Bluetooth headsets, USB-receiver wireless headsets (Logitech G733, HyperX, Razer, SteelSeries…), wired headphones or speakers.
- ✅ **Remembers your settings**: line input, output, volume and which phones auto-connect.
- ✅ **Private**: it records nothing, never goes online and never changes your default audio device.

## Bluetooth vs. cable

| | Bluetooth | Cable (Line In) |
|---|---|---|
| Cable needed | No | USB-C → 3.5 mm jack |
| Latency | ~150–250 ms (normal for A2DP) | ~60 ms |
| Quality | Digital (SBC/AAC, depends on the phone) | Analog (may pick up some hum) |
| Phone calls | No (A2DP carries media only) | Yes, if the phone sends them to the jack |
| PC requirement | Bluetooth adapter | Line In port |

## Requirements

- Windows 10 version 2004 (build 19041) or later, or Windows 11, 64-bit.
- **For Bluetooth:** a Bluetooth adapter, and the phone paired with the PC.
- **For the cable:** a **Line In** jack (usually the **blue** one on the back panel) and a USB-C (or Lightning) to 3.5 mm male cable. Some phones need an adapter with a built-in DAC.

## Installation

### Option 1: download the executable

1. Go to [**Releases**](../../releases/latest) and download `ChannelMixer-win-x64.zip`. It includes .NET, so nothing else needs to be installed.
2. Unzip it into a folder, for example `%LOCALAPPDATA%\Programs\ChannelMixer`.
3. Run `ChannelMixer.exe` and tick **Start with Windows**.

### Option 2: build from source

```powershell
git clone https://github.com/Pharsat/channel-mixer-celular.git
cd channel-mixer-celular
dotnet build -c Release
# or, for a self-contained single-file executable:
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

## Usage

### Bluetooth

1. Click **Pair a phone…** and pair your phone with the PC (one time only).
2. The phone appears under **Paired phones**, checked for auto-connect. Channel Mixer connects to it automatically. You can also pick the PC as the audio output on the phone, or click **Connect now**.
3. Play something on the phone. You will hear it on your headset, mixed with your PC audio.

Uncheck a phone to stop auto-connecting to it.

### Cable

1. Plug the USB-C end into the phone and the 3.5 mm jack into **Line In** on the back of the PC. Do not use the headphone output (green) or the microphone input (pink).
2. If Realtek asks what you plugged in, choose **Line In**.
3. Play music on the phone at low volume and raise it gradually. The **Input signal** meter should move.
4. In **Play on**, select the same headphones that Windows uses, so both sources reach the same headset.

Closing the window keeps the app in the tray. From the tray icon you can open it, pause the cable, connect the phone or exit.

### Command-line options

| Argument | Action |
|---|---|
| `--tray` | Starts minimized in the tray (used by the automatic startup). |
| `--install-startup` | Registers automatic startup and exits. |
| `--diagnostics <file.txt>` | Writes the detected line inputs, outputs, Bluetooth support and paired phones to the file. |

## Troubleshooting

| Problem | Solution |
|---|---|
| The phone does not appear under **Paired phones** | Pair it first (**Pair a phone…**). Only paired phones that can send audio are listed. |
| *"Out of range or phone Bluetooth is off"* | Turn on Bluetooth on the phone and bring it closer. The app retries every 15 seconds, or click **Connect now**. |
| The phone shows as **Connected** but you hear nothing | Click **Connect now** to rebuild the Bluetooth link. Since 2.0.1 this happens automatically after the phone comes back into range. |
| Bluetooth audio stutters | Move the phone closer to the PC. 2.4 GHz Wi-Fi and USB 3 devices near the Bluetooth adapter can cause interference. |
| *"Waiting for the cable on Line In"* even though it is plugged in | Make sure the jack is in the blue port (Line In) and that the Realtek console assigns that port to **Line In**. |
| *"Line In is disabled"* | Open **Windows sound settings → More sound settings → Recording**, right-click *Line In* and choose **Enable**. |
| Line In shows as active but the meter does not move | The phone is not sending audio over USB-C. Try another cable or an adapter with a DAC, and raise the phone volume. |
| You hear a hum on the cable | That is ground-loop noise, common with analog connections. Lower the app volume and raise the phone volume, or unplug the phone charger. |
| You can't hear the PC audio | In Windows, select the same output you chose in Channel Mixer. |

## Under the hood

- **Bluetooth:** Channel Mixer uses the native Windows API [`AudioPlaybackConnection`](https://learn.microsoft.com/uwp/api/windows.media.audio.audioplaybackconnection) (Windows 10 2004+). It turns the PC into an A2DP Sink for each enabled phone. A `DeviceWatcher` tracks paired phones, and the app retries `OpenAsync` every 15 seconds while a phone is enabled but not connected. Windows plays the received stream on the default output.
- **Cable:** the app uses **WASAPI** through [NAudio](https://github.com/naudio/NAudio) to capture the line input in shared mode and play it on the chosen output with a small buffer. Every 750 ms it checks the endpoint state (*Active*, *Unplugged* or *Disabled*). It only lists line-level inputs, so microphones are never picked.
- **Volume:** the slider sets the volume of only the phone audio sessions. The cable audio plays in the app's own session, and the Bluetooth audio in the Windows *"… A2DP SNK"* session. Your PC apps are not affected.
- A small rolling log of Bluetooth connection events is written to `%LOCALAPPDATA%\ChannelMixer\channelmixer.log`.
- Automatic startup is registered under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` and preferences under `HKCU\Software\ChannelMixerCelular`. No administrator rights required.

### Project structure

```
ChannelMixer.csproj   .NET 10 WinForms project (net10.0-windows10.0.19041.0) + NAudio.Wasapi
Program.cs            Entry point, single instance, automatic startup, diagnostics, audio device listing
MixerForm.cs          Window, tray icon, cable route management, Bluetooth phone watcher, shared volume
AudioRoute.cs         WASAPI Line In capture → buffer → playback
PhoneLink.cs          Bluetooth A2DP Sink connection for one phone: enable, connect, retry
assets/               App icon (.ico) and README image
```

## Uninstall

1. Untick **Start with Windows**, or delete the `ChannelMixerCelular` value under `HKCU\...\Run`.
2. Exit from the tray icon and delete the program folder.
3. Optional: delete the `HKCU\Software\ChannelMixerCelular` key and the `%LOCALAPPDATA%\ChannelMixer` log folder.

## Changelog

### 2.0.1
- Fix: after the phone went out of range (or Bluetooth was turned off) and came back, it showed **Connected** but no audio played. The app now rebuilds the Bluetooth link a few seconds after any reconnection.
- **Connect now** on a connected phone rebuilds its link, as a manual fix.
- Connection events are logged to `%LOCALAPPDATA%\ChannelMixer\channelmixer.log` for troubleshooting.

### 2.0.0
- New: **Bluetooth mode**. Receive your phone's audio wirelessly (A2DP Sink) with auto-connect and notifications.
- New: app icon.
- One phone volume slider for both cable and Bluetooth.
- English interface. `--diagnostico` is now `--diagnostics`.
- Requires Windows 10 2004 (build 19041) or later.

### 1.0.0
- First release: Line In (cable) to headset mixing, with automatic startup.

## Contributing

Issues and pull requests are welcome! If this helped you, leave a ⭐ so more people can find it.

## License

[MIT](LICENSE) © Pharsat

---

*Keywords: phone audio to PC, listen to phone through PC headphones, use PC as Bluetooth speaker, Bluetooth audio receiver for Windows 11, A2DP sink Windows, mix phone and PC audio, line in to headphones, USB-C aux to PC, "Listen to this device" alternative, audio passthrough, Bluetooth headset, AudioPlaybackConnection, NAudio WASAPI, C# WinForms.*
