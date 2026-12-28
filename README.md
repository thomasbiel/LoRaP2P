# LoRaP2P Console

.NET 10 LoRa P2P console for Raspberry Pi. It supports the Adafruit RFM95W Radio Bonnet over SPI and the Waveshare SX1262 868M LoRa HAT over GPIO UART.

> The current implementation is Raw LoRa, not LoRaWAN. `TxDone` only confirms that the RFM95 has completed transmission.

Project documentation, CLI help, and application diagnostics are in English.
Both CLIs use an English .NET UI culture, and microphone capture uses the
`C` locale for ALSA diagnostics. Numeric culture is unchanged. Received messages
and recognized speech retain their original language; the default Vosk model
continues to recognize German speech.

The complete product concept is in [docs/PRD.md](docs/PRD.md).
The P2P expansion is specified in
[docs/p2p/README.md](docs/p2p/README.md).

## Select the radio board

Set `Hat` in the published `appsettings.json` or in the file supplied through
`--config`. See the [hardware validation report](docs/radio-validation.md)
for the tested modules, receive profiles, and results.

| Board | `Hat` value | Connection |
| --- | --- | --- |
| Adafruit RFM95W Radio Bonnet | `AdafruitRadioBonnet` (default) | SPI0/CE1, I²C OLED, GPIO buttons |
| Waveshare SX1262 868M LoRa HAT | `WaveshareSx1262` | GPIO UART and GPIO mode selection |

### Adafruit Radio Bonnet

| Bonnet signal | Raspberry Pi |
| --- | --- |
| SPI | SPI0 |
| CS | CE1 |
| RST | BCM GPIO25 |
| DIO0 | BCM GPIO22 |
| DIO1 | BCM GPIO23, not used |
| DIO2 | BCM GPIO24, not used |

Connect a suitable 868 MHz antenna before transmitting. Both board profiles default to 868.125 MHz. The Adafruit profile uses a 1% duty cycle for this German EU868 sub-band.

#### Prepare the Raspberry Pi for the Bonnet

Enable SPI for the RFM95W and I2C for the Bonnet OLED. The console uses
the OLED during `--check` and normal operation.

```bash
sudo raspi-config nonint do_spi 0
sudo raspi-config nonint do_i2c 0
sudo usermod -aG spi,i2c,gpio "$USER"
```

Restart the Pi, then verify both device files:

```bash
ls -l /dev/spidev0.1 /dev/i2c-1
```

### Waveshare SX1262 868M LoRa HAT

With the Pi powered off, set the HAT's UART selection jumpers to **B** and
remove **both M0 and M1 jumpers**. The console controls the mode from BCM
GPIO22 and GPIO27. Attach the 868 MHz antenna. In `sudo raspi-config`,
open **Interface Options → Serial Port**, disable the serial login shell
and enable the serial hardware. Add the user to the device groups and reboot.

```bash
sudo usermod -aG dialout,gpio "$USER"
```

Set the values below in the radio configuration. Omit the `Waveshare`
object to use the defaults.

```json
{
  "Hat": "WaveshareSx1262",
  "Waveshare": {
    "PortName": "/dev/serial0",
    "OutputPowerDbm": 10,
    "PacketRssiEnabled": true
  }
}
```

Run `./LoRaP2P.Console --check` to read the current channel over UART. The
check exits after the register read. On a normal start the console applies
a temporary profile with 868.125 MHz, 2.4 kbps air rate, 9600 8N1 UART,
240-byte module packets, transparent mode, and firmware Listen Before Talk
(LBT). The `Waveshare` settings
allow 10 or 13 dBm. The console estimates a conservative delay between
transmissions for the 1% duty-cycle rule. Ensure the antenna and output
power meet the applicable ERP limit.
[Waveshare setup](https://www.waveshare.com/wiki/SX1262_868M_LoRa_HAT) ·
[German SRD allocation](https://www.bundesnetzagentur.de/DE/Fachthemen/Telekommunikation/Frequenzen/Allgemeinzuteilungen/_DL/vfg91_2025.pdf?__blob=publicationFile&v=3#page=17)

On two Waveshare nodes running LoRaP2P, start with `receive 60` on one and
`send text ping` on the other. The UART backend frames the byte stream so
that it can recover individual packets. It supports `send`, `receive`,
`listen`, `send-to`, and `broadcast`. The limit is 236 payload bytes for
`send` and 224 application bytes for P2P after its 12-byte header. Both
modules need matching network IDs and module key settings. UART writes do
not confirm radio transmission. Use a matching P2P ACK to verify delivery.
The Waveshare console adds four seconds to the configured P2P ACK timeout
for possible LBT delays on the outgoing data and the returning ACK.

The E22-900T22S always adds an 8-byte header and XOR obfuscation over the air,
even with key `0`. The reverse-engineered
[E22 over-the-air format](docs/radio-validation.md#e22-over-the-air-format)
is supported by the Adafruit console through the optional top-level
`E22Compatibility` object. Set the same values on both Pis:

```json
{
  "Hat": "AdafruitRadioBonnet",
  "E22Compatibility": {
    "NetworkId": 0,
    "Address": 0,
    "EncryptionKey": 0
  },
  "FrequencyHertz": 868125000,
  "SpreadingFactor": "Sf11",
  "Bandwidth": "Khz500",
  "CodingRate": "FourOfFive",
  "PreambleSymbols": 16,
  "SyncWord": 84,
  "PayloadCrcEnabled": true,
  "ImplicitHeader": false,
  "InvertIq": false,
  "LowDataRateOptimize": true
}
```

`SyncWord` must be `84` (`0x54`). The E22-900T22S uses SX1262 sync word
`0x5444`, which corresponds to SX1276 sync word `0x54`. The usual raw-LoRa
value `0x34` can receive E22 transmissions on the RFM95, but the E22 ignores
RFM95 transmissions using `0x34`. The console validates this profile when
`E22Compatibility` is enabled. The Waveshare side takes the same
`E22Compatibility` object and writes it into the temporary E22 profile.
Bidirectional Waveshare-to-Adafruit text delivery is verified with keys `0`
and `0x1234`; see the [validation report](docs/radio-validation.md#bidirectional-mixed-board-result).

`probe` tests the Waveshare UART. `probe --model --firmware` reads both the
module model and firmware version. `status` shows
the configured profile. By default, `receive`, `listen`, and `peers`
show the packet RSSI reported by the receiving module. Set
`Waveshare.PacketRssiEnabled` to `false` to disable this reporting.
`reset` reapplies the profile and `register dump` reads module registers
`0x00` through `0x06`. Edit the `Waveshare` object and restart to change
its UART port, power, or packet RSSI setting. The interactive `configure`
command applies to the Radio Bonnet.

## Build and test

Requirement on the development computer: .NET SDK 10.

```powershell
dotnet restore
dotnet build LoRaP2P.slnx --configuration Release
dotnet test LoRaP2P.slnx --configuration Release
```

The tests use NUnit with fake register, UART, and radio transports. They run
without radio hardware.

NuGet versions are centrally managed in [Directory.Packages.props](Directory.Packages.props).
The tests use NUnit 5.0.0, NUnit3TestAdapter 6.4.0, and
Microsoft.NET.Test.Sdk 18.13.0.

## Publish for Raspberry Pi OS 64-bit

```powershell
dotnet publish src/LoRaP2P.Console/LoRaP2P.Console.csproj `
  --configuration Release `
  --runtime linux-arm64 `
  --self-contained true `
  --output artifacts/linux-arm64
```

Copy the contents of `artifacts/linux-arm64` to the Pi and start it there:

```bash
chmod +x LoRaP2P.Console
./LoRaP2P.Console
```

Alternative configuration:

```bash
./LoRaP2P.Console --config /etc/LoRaP2P/radio.json
```

All fields, valid values, interactions, and duty-cycle and EU868 notes are in the
[radio configuration documentation](docs/radio-configuration.md).

Alternative P2P configuration:

```bash
./LoRaP2P.Console --peer-config /var/lib/lorap2p/p2p.json
```

Check the selected radio board:

```bash
./LoRaP2P.Console --check
```

For the Adafruit Bonnet, the check runs the reset sequence, verifies SPI/CE1 communication using the
SX1276 version register, applies the radio configuration, and checks standby
status. The OLED then shows `RFM9x: Detected`. The buttons on GPIO5, GPIO6, and
GPIO12 show `Ada`, `fruit`, and `Radio`, respectively. The test runs until
Ctrl+C. It sends no packet and requires no peer.

### Framework-dependent builds

For a framework-dependent `linux-arm64` build with .NET 10 installed in
`~/.dotnet`, set `DOTNET_ROOT_ARM64` so `./LoRaP2P.Console` can find the
runtime. Use the actual .NET installation directory if it differs.
[.NET environment variables](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-environment-variables#dotnet_root-dotnet_rootx86-dotnet_root_x86-dotnet_root_x64)

Run this in the current shell or add it near the top of `~/.bashrc`, before
the early return for non-interactive shells. This placement also covers
commands run directly over SSH. Open a new SSH session after editing the file.

```bash
export DOTNET_ROOT_ARM64="$HOME/.dotnet"
```

Run `./LoRaP2P.Console --check` from the application directory to verify the
setup. The self-contained publish above includes its own .NET runtime.

## Commands

```text
probe
probe --model
probe --firmware
cad 5
status
reset
configure frequency 868.125
configure sf 7
configure bandwidth 125
configure power 14
send text ping
send hex DEADBEEF
receive 10
register read 0x42
register dump
peer id 1
peer add 2
listen
send-to 2 text "hello peer"
send-to 2 hex DEADBEEF
broadcast text "hello all"
peers
stats
export-chat /home/pi/LoRaP2P/sessions/session.jsonl
export-chat /home/pi/LoRaP2P/sessions/session.jsonl /home/pi/chat.html
quit
```

The Adafruit driver checks for LoRa preambles with Channel Activity Detection
(CAD) before each transmission. If it detects activity, it pauses briefly and
scans again. A timeout ends the send attempt. Both drivers continue to apply
their duty-cycle pacing. The Adafruit receiver stays active until `receive`
gets one packet or reaches the requested timeout. `cad 5` counts scans and
preamble detections at the current Adafruit settings for five seconds.

With a single Bonnet, SPI, registers, modem configuration, FIFO, and `TxDone`
can be checked. Use a second compatible Raw LoRa transceiver with a matching
profile to verify application payload delivery.

## Raw LoRa P2P

Addressed P2P communication uses versioned binary frames, 16-bit device IDs,
ACKs, at most three retries, and random backoff. The supplied `p2p.json` initially
configures local ID 1 and no peers. `peer id` and `peer add` save changes
atomically to this file.

`send-to` reports delivery only after a matching peer ACK.
`broadcast` expects no ACK. `listen` runs until Ctrl+C and acknowledges valid
directly addressed frames. The current P2P version is neither authenticated nor
encrypted; AES-GCM is planned as a later expansion.

In normal operation, the OLED shows received broadcast text without an
additional status line. Text is wrapped to four lines of up to 21 characters
each. Longer messages scroll upward one line at a time, then leave the last page
displayed. A new broadcast message replaces the current display. Unsupported
characters are shown as `?`.

On the first transmission or reception, the application opens a JSONL session
file for each local ID and peer under `~/LoRaP2P/sessions`. Each line contains
exactly one JSON object with timestamp, direction, IDs, sequence number, text
and hexadecimal representation, and delivery or reception status. The file
remains open until the process ends. Broadcasts are stored in a separate
`peerbroadcast` session.

`export-chat <session.jsonl> [output.html]` creates a standalone HTML file with
chat bubbles. Without an output path, it is placed beside the JSONL file.
Export can also run while the session is still being written.

Wire format, architecture, operation, and tests are documented in
[docs/p2p/README.md](docs/p2p/README.md).

## Passive LoRa monitor

`LoRaP2P.Monitor` receives on one HAT, cycles through the scan profiles, and
stores the received packets in a single JSON array. It sends no radio packets
or acknowledgements. Give the monitor exclusive access to the selected HAT.

```powershell
dotnet publish src/LoRaP2P.Monitor/LoRaP2P.Monitor.csproj `
  --configuration Release `
  --runtime linux-arm64 `
  --self-contained true `
  --output artifacts/monitor/linux-arm64
```

Copy the published folder to your Pi. Start the monitor there and stop it with
Ctrl+C.

```bash
./LoRaP2P.Monitor --config appsettings.json --output lora-capture.json
```

Add `--once` to stop after one full pass and print the number of profiles visited.

On the Adafruit Radio Bonnet, the OLED shows the active frequency, the last
reported SNR, and the number of packets found followed by the number reported
with a valid CRC. The counters cover the current run. The SNR stays visible
through frequency changes and shows `--` until the first measurement. Enable
I2C as described in the [Bonnet setup](#prepare-the-raspberry-pi-for-the-bonnet).
Use `--no-display` for headless operation.

The monitor ships with its own
[`appsettings.json`](src/LoRaP2P.Monitor/appsettings.json). It loads the file
next to the executable by default. The default capture path is
`lora-capture.json` in the working directory. Each receive window adds its
packets to the same file. Existing captures are kept when the monitor restarts.
The `.lock` sidecar reserves the file for one monitor process while it is open.

### Scan settings

`DwellMilliseconds` sets the receive window per profile and defaults to 2000.
The monitor listens to one profile at a time. A packet needs to arrive while
its profile is active and finish within that window. Allow a longer window
for long packets at slow modulation settings.

- **Adafruit Radio Bonnet** uses `Hat` set to `AdafruitRadioBonnet`. The
  default plan starts at 868.125 MHz and sweeps 863 to 870 MHz at 125 kHz
  intervals. At each center frequency it visits SF7 through SF12, bandwidths
  125, 250 and 500 kHz, sync words `0x34` and `0x12`, and both IQ polarities.
  A default pass covers 4104 profiles and takes about 2 hours 17 minutes
  of receive time. `Adafruit.FrequenciesHertz` can set an ordered list of
  specific centers in place of `StartFrequencyHertz`, `EndFrequencyHertz` and
  `FrequencyStepHertz`. `SpreadingFactors`, `Bandwidths`, `SyncWords` and
  `IqInversions` select the values combined at every center. Set
  `ScanAllSyncWords` to `true` to include all 256 sync words. The
  `Adafruit.Radio` object holds the Bonnet pin settings and the settings shared
  by every profile. The receive profiles use explicit LoRa headers.
- **Waveshare SX1262** uses `Hat` set to `WaveshareSx1262` and the
  [UART and jumper setup described above](#waveshare-sx1262-868m-lora-hat).
  It starts at channel 18 and 2400 bps and covers channels 13 through 19
  (863.125 through 869.125 MHz) at all eight documented air rates.
  Set `Waveshare.Channels` or `Waveshare.AirRatesBitsPerSecond` to narrow the
  scan. `Waveshare.Radio` sets the UART device and module configuration shared
  by all profiles. The monitor records the packets the module delivers via the
  Waveshare driver. [E22-900T22S register reference](https://99tech.com.au/mx-m/lora/lora-e22-900t22s_usermanual_v1.4.pdf#page=15)

Each object records the Pi's UTC reception time, the complete active receive
profile, and the payload as hex. Printable UTF-8 is also available in `text`.
`crcValid`, `rssiDbm` and `snrDb` contain the measurements the selected driver
reports. `null` indicates unavailable measurements or text. Packets that the
driver flags with a failed CRC keep their raw bytes and CRC flag.

```json
{
  "timestamp": "2026-12-26T13:30:00Z",
  "profile": {
    "hat": "AdafruitRadioBonnet",
    "frequencyHertz": 868125000,
    "spreadingFactor": 7,
    "bandwidthHertz": 125000,
    "codingRate": "FourOfFive",
    "syncWord": 52,
    "invertIq": false,
    "preambleSymbols": 8,
    "payloadCrcEnabled": true,
    "implicitHeader": false,
    "lowDataRateOptimize": false
  },
  "payloadHex": "48616C6C6F",
  "text": "Hallo",
  "crcValid": true,
  "rssiDbm": -74,
  "snrDb": 3.5
}
```

## Speech on the Bonnet Display

The separate `LoRaP2P.SpeechDisplay` CLI tool captures an ALSA microphone,
recognizes speech offline with Vosk, and displays text scrolling upward one
line at a time on the Bonnet OLED. It uses neither SPI nor the radio module.
An external microphone, such as a USB microphone, is required.

```powershell
dotnet publish src/LoRaP2P.SpeechDisplay/LoRaP2P.SpeechDisplay.csproj `
  --configuration Release `
  --runtime linux-arm64 `
  --self-contained true `
  --output artifacts/speech-display/linux-arm64
```

The native ARM64 library `libvosk.so` is published automatically.
Without `--model`, the tool automatically downloads the default German model
to `~/LoRaP2P/models` on first start and uses it from the cache thereafter:

```bash
./LoRaP2P.SpeechDisplay \
  --device plughw:1,0 \
  --scroll-ms 1000
```

Complete setup, microphone checks, and troubleshooting are documented in
[docs/speech-display.md](docs/speech-display.md). `--model-url <https-url>`
selects another model archive; `--model <path>` uses a local model without
downloading. Only initial model provisioning requires Internet. The speech model
and Linux system libraries are not part of the self-contained .NET output.

## Project structure

```text
src/LoRaP2P.Console/Commands    CommandLineParser verbs for the interactive console
src/LoRaP2P.Console             Configuration and application composition
src/LoRaP2P.Display.RadioBonnet Shared SSD1306 driver, font, and text layout
src/LoRaP2P.Monitor             Passive radio profile scanning and JSON capture
src/LoRaP2P.SpeechDisplay       ALSA microphone, Vosk, and scrolling OLED output
src/LoRaP2P.Protocol             P2P frames, ACKs, retries, peers, and statistics
src/LoRaP2P.Radio                Hardware-independent radio API and shared types
src/LoRaP2P.Radio.Rfm9x          SPI/GPIO transport and SX1276/RFM95 driver
src/LoRaP2P.Radio.Waveshare      GPIO UART and SX1262 HAT driver
tests/LoRaP2P.Console.Tests     Hardware-free command-processing tests
tests/LoRaP2P.Display.RadioBonnet.Tests Hardware-free OLED layout and framebuffer tests
tests/LoRaP2P.Monitor.Tests     Hardware-free scan and capture tests
tests/LoRaP2P.Protocol.Tests    Hardware-free P2P protocol tests
tests/LoRaP2P.Radio.Rfm9x.Tests Hardware-free radio-driver tests
tests/LoRaP2P.Radio.Waveshare.Tests Hardware-free Waveshare driver and adapter tests
tests/LoRaP2P.SpeechDisplay.Tests Hardware-free speech, microphone, and model tests
tests/LoRaP2P.TestSupport       Shared test doubles and CLI assertions
docs/PRD.md                     Product requirements and expansion stages
```
