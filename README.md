# Channel Mixer - Celular 🎧📱➕💻

**Escucha el audio de tu celular y el de tu PC al mismo tiempo en tus audífonos.** Channel Mixer es una app ligera, gratuita y de código abierto para **Windows 10/11** que toma el sonido que entra por la **entrada de línea (Line In)** de tu PC, por ejemplo desde un celular Android o iPhone con un cable **USB-C a jack de 3,5 mm (aux)**, y lo reproduce en la salida que elijas: diadema Bluetooth, audífonos inalámbricos USB, gamer headset o bocinas.

> *Mezclar audio del celular y la PC* · *escuchar el celular en la PC* · *combinar dos fuentes de audio en Windows* · *Line In a audífonos Bluetooth* · *"Escuchar este dispositivo" mejorado*

[English version below](#english)

---

## ¿Para qué sirve?

Imagina que estás jugando o trabajando en la PC con tu diadema y quieres oír también la música, una llamada, un video o las notificaciones de tu celular, **sin quitarte los audífonos ni cambiar de dispositivo**. Channel Mixer hace de puente:

```
 Celular ──(USB-C → jack 3,5 mm)──► Line In de la PC ──► Channel Mixer ──► Tus audífonos
                                                                             ▲
                                          Audio de Windows (juegos, Discord) ┘
```

Windows mezcla las dos fuentes y oyes ambas a la vez, cada una con su propio volumen.

## Características

- ✅ **Arranque automático con Windows**: se inicia minimizada en la bandeja del sistema.
- ✅ **Detecta cuando conectas el cable**: en cuanto Windows marca *Line In* como conectada, empieza a transmitir. Si lo desconectas, se pausa y espera.
- ✅ **Funciona con cualquier salida**: diademas Bluetooth, inalámbricas por receptor USB (Logitech G733, HyperX, Razer, SteelSeries…), audífonos con cable o bocinas.
- ✅ **Volumen independiente** para el audio del celular.
- ✅ **Medidor de señal** para confirmar que llega audio.
- ✅ **Baja latencia** con WASAPI en modo compartido (sin drivers extra ni cables virtuales).
- ✅ **Recuerda tu configuración** (entrada, salida y volumen).
- ✅ **Privada**: no graba nada a disco, no usa internet y no cambia tu dispositivo de audio predeterminado.
- ✅ Interfaz en español, ligera y sin publicidad.

## Requisitos

| Necesitas | Detalles |
|---|---|
| Windows 10 u 11 (64 bits) | |
| Una PC con **entrada de línea (Line In)** | Normalmente el conector **azul** del panel trasero (tarjetas Realtek y similares). |
| Un cable **USB-C (o Lightning) a jack 3,5 mm macho** | El celular debe enviar audio por ese puerto. Algunos celulares necesitan un adaptador con DAC integrado. |
| [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) | Solo si usas la versión compilada por ti mismo; la descarga de *Releases* ya lo incluye. |

## Instalación

### Opción 1: descargar el ejecutable

1. Ve a [**Releases**](../../releases/latest) y descarga `ChannelMixer-win-x64.zip`.
2. Descomprímelo en una carpeta, por ejemplo `%LOCALAPPDATA%\Programs\ChannelMixer`.
3. Ejecuta `ChannelMixer.exe`. Para que inicie con Windows, marca **Iniciar con Windows** en la ventana. También puedes ejecutar `ChannelMixer.exe --install-startup`.

### Opción 2: compilar desde el código

```powershell
git clone https://github.com/Pharsat/channel-mixer-celular.git
cd channel-mixer-celular
dotnet build -c Release
# o, para un ejecutable autocontenido:
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Requiere el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0).

## Uso

1. Conecta el USB-C al celular y el jack de 3,5 mm a **Line In** en el panel trasero de la PC. No lo conectes a la salida de audífonos (verde) ni a la entrada de micrófono (rosa).
2. Si Realtek pregunta qué conectaste, selecciona **Entrada de línea**.
3. Pon música en el celular con el volumen bajo y súbelo poco a poco. El medidor **Señal de entrada** de Channel Mixer debe moverse.
4. Selecciona los mismos audífonos en Windows y en Channel Mixer. Windows combina ambas fuentes; el control de la app solo cambia el volumen del celular.

Al cerrar la ventana con la X, la app sigue en la bandeja. Desde su icono puedes abrirla, pausarla o salir.

### Opciones de línea de comandos

| Argumento | Acción |
|---|---|
| `--tray` | Inicia minimizada en la bandeja (es la que usa el arranque automático). |
| `--install-startup` | Registra el arranque automático y termina. |
| `--diagnostico <archivo.txt>` | Escribe en el archivo los dispositivos de entrada/salida detectados y su estado. |

## Solución de problemas

| Problema | Solución |
|---|---|
| *"Esperando el cable en Line In"* aunque está conectado | Revisa que el jack esté en el puerto azul (Line In) y que en la consola de Realtek el puerto esté asignado a **Entrada de línea**. |
| *"Habilita Line In en Sonido de Windows"* | Abre **Sonido de Windows → Más opciones de sonido → Grabación**, haz clic derecho en *Line In* y elige **Habilitar**. |
| Line In aparece activa pero el medidor no se mueve | El celular no está enviando audio por USB-C. Prueba con otro cable o adaptador con DAC y sube el volumen del celular. |
| Se oye un zumbido | Es ruido de tierra típico de conexiones analógicas. Baja el volumen de la app y sube el del celular, o desconecta el cargador del celular. |
| No oigo el audio de la PC | Selecciona en Windows la misma salida que elegiste en Channel Mixer. |
| No aparece mi entrada en la lista | Solo se listan entradas de tipo *línea*. Ejecuta `ChannelMixer.exe --diagnostico diag.txt` y revisa el archivo. |

## ¿Cómo funciona?

- Usa **WASAPI** (Windows Audio Session API) a través de [NAudio](https://github.com/naudio/NAudio) para capturar la entrada de línea en modo compartido y reproducirla en la salida elegida con un búfer pequeño (~60 ms de latencia).
- Cada 750 ms revisa el estado del endpoint (*Activo*, *Desconectado* o *Deshabilitado*), así detecta cuándo conectas o quitas el cable y cuándo se conecta la diadema.
- Filtra las entradas de captura por *form factor* = **LineLevel**, para no tomar micrófonos por error.
- El arranque automático se registra en `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` y las preferencias en `HKCU\Software\ChannelMixerCelular`. No requiere permisos de administrador.

### Estructura del proyecto

```
ChannelMixer.csproj   Proyecto WinForms .NET 10 + NAudio.Wasapi
Program.cs            Punto de entrada, instancia única, arranque automático, diagnóstico
MixerForm.cs          Ventana, icono de bandeja y detección de conexión
AudioRoute.cs         Captura WASAPI → búfer → reproducción con control de volumen
```

## Desinstalar

1. Desmarca **Iniciar con Windows** (o borra el valor `ChannelMixerCelular` en `HKCU\...\Run`).
2. Sal desde el icono de la bandeja y borra la carpeta del programa.
3. Opcional: borra la clave `HKCU\Software\ChannelMixerCelular`.

## Contribuir

¡Los *issues* y *pull requests* son bienvenidos! Si te sirvió, deja una ⭐ para que más gente lo encuentre.

## Licencia

[MIT](LICENSE) © Pharsat

---

<a name="english"></a>
## English

**Channel Mixer** is a free, open-source, lightweight **Windows 10/11** tray app that lets you **hear your phone and your PC audio at the same time on one headset**. Plug your phone into the PC's **Line In** jack using a **USB-C to 3.5 mm aux cable**. Channel Mixer detects the connection and routes the line-in audio in real time (low-latency WASAPI) to any output you choose: Bluetooth headphones, USB wireless gaming headsets, or speakers. Windows then mixes it with your games, Discord, music and so on.

**Features:** starts with Windows, plug-and-play cable detection, separate phone volume, signal meter, remembers settings, no virtual audio cable or drivers needed, no recording, no admin rights.

**Quick start:** download the latest [release](../../releases/latest), run `ChannelMixer.exe`, tick **Iniciar con Windows** ("Start with Windows"), plug the cable into the blue **Line In** port and play something on your phone.

**Build:** `dotnet build -c Release` (.NET 10 SDK).

*Keywords: phone audio to PC, listen to phone through PC headphones, line in to headphones, mix phone and PC audio, USB-C aux to PC, Windows line-in monitor, "Listen to this device" alternative, audio passthrough, Bluetooth headset, NAudio WASAPI loopback, C# WinForms.*
