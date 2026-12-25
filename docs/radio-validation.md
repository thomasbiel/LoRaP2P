# Radio hardware validation

These observations come from running the published LoRaP2P console on two
Raspberry Pis. See the [README](../README.md#select-the-radio-board) for setup
and the [radio configuration reference](radio-configuration.md) for defaults.

## Hardware and local checks

| Board used in the test | Hardware | Local result |
| --- | --- | --- |
| Raspberry Pi 3 | Waveshare SX1262 868M HAT with Ebyte E22-900T22S | GPIO UART responded on channel 18 at 868.125 MHz. |
| Raspberry Pi Zero 2 W | Adafruit Radio Bonnet with RFM95W | SPI probe returned SX1276 version `0x12`. The OLED and standby check passed. |

On the Waveshare Pi, enabling the GPIO UART and disabling the serial login
made `/dev/serial0` available. It resolved to `/dev/ttyS0` on this device.
The UART jumpers were on **B**, and both mode jumpers were removed so the
console could set M0 and M1 through GPIO. The `Hat` setting selects the
driver, and the probe checks the selected device.

An earlier Bonnet receive path used a hardware single-receive window of
about 102 ms in the default profile. The console now keeps the modem in
continuous receive until the first packet, the requested timeout, or
cancellation. The timeout test returned to standby, and quitting released
the GPIO line for DIO0 cleanly.

## Waveshare module and packet RSSI

In the Waveshare console, run the model and firmware query and read the
temporary receive configuration.

```text
probe --model --firmware
register read 0x06
```

| Check | Result on the tested HAT |
| --- | --- |
| Module model | `E22-900T22S` |
| Firmware version | `7453-0-23` |
| Register `0x06` with packet RSSI enabled | `0x90`, packet RSSI and LBT enabled |
| Register `0x06` with packet RSSI disabled | `0x10`, LBT enabled |

The console uses the E22 read-only model and firmware queries and checks
the UART configuration mode before issuing them. The firmware appends the
RSSI byte to its UART output for a received packet. The driver consumes that
byte separately from the payload, converts it to dBm, and makes it available
to `receive`, `listen`, and `peers`.
[Ebyte E22-T manual, sections 7.1.3, 7.1.4 and 7.1.24](https://www.notice-facile.com/en/manual/1855103/ebyte%2Be22-t-series)
· [Waveshare register description](https://www.waveshare.com/wiki/LoRa-HAT-Reg)

The hardware check verified the two register settings. NUnit tests cover
RSSI arriving in a separate UART read, multiple buffered packets, and
reception with RSSI disabled. The hardware run used one E22. An over-the-air
check of Waveshare packet RSSI remains open with a compatible transmitter.

## Mixed-board receive trial

The Waveshare Pi sent from its normal transparent UART profile at
868.125 MHz with a 2.4 kbps air rate, 10 dBm configured output power, and
LBT enabled. Both boards had 868 MHz antennas attached. The Pi Zero used
the Adafruit profile for receive-only measurements. With the default SF7
and 125 kHz profile, `receive` timed out.

At SF11 and 500 kHz, the idle CAD control returned zero detections in 502
scans. A window that included a Waveshare send returned 28 detections in
1,303 scans. A single transmission can trigger several CAD scans.
Receive trials with sync word `0x12` and with the eight-symbol preamble
setting at `0x34` timed out.

The following Adafruit settings yielded repeatable `RxDone` with a valid
payload CRC.

| Adafruit setting | Value used for reception |
| --- | --- |
| `FrequencyHertz` | `868125000` |
| `SpreadingFactor` | `Sf11` |
| `Bandwidth` | `Khz500` |
| `CodingRate` | `FourOfFive` |
| `SyncWord` | `52` decimal (`0x34`) |
| `PreambleSymbols` | `64` |
| `PayloadCrcEnabled` | `true` |
| `ImplicitHeader`, `InvertIq` | `false` |
| `LowDataRateOptimize` | `true` |

Two packets had CRC errors with `LowDataRateOptimize` left on automatic
at this bandwidth. With the option enabled, two packets passed CRC at
−38 and −39 dBm. The two three-byte test texts each occupied seven
bytes at the sending UART after application framing. Each CRC-valid
RFM95 payload contained 15 bytes and lacked the original test text.

`RxDone` with a valid CRC verifies LoRa packet reception from Waveshare to
Adafruit. The trial used the raw `send` and `receive` commands. The
[E22 compatibility layer](#e22-over-the-air-format) now decodes the E22 header
and payload so that the Adafruit console receives the original application
payload.

The historical `SyncWord` value `0x34` works for RFM95 reception of E22 packets
because SX1276 sync-word matching is tolerant, but an E22 receiver requires the
SX1262 sync word `0x5444`, which corresponds to SX1276 `SyncWord` `84`
(`0x54`). The mixed-board profile therefore uses `84` in both directions.

## UART and radio payloads

The Waveshare driver wraps one application packet in a COBS frame with a
length byte and zero delimiters before writing it to the UART. The E22
firmware packages that serial data for radio transmission. Ebyte
documents module-managed encryption and describes transparent mode at the
UART interface of a compatible receiving module.
[LoRaP2P UART framing](../src/LoRaP2P.Radio.Waveshare/WaveshareFraming.cs)
· [Ebyte E22-T manual, sections 7.1.11, 7.1.13 and 7.1.16](https://www.notice-facile.com/en/manual/1855103/ebyte%2Be22-t-series)

The inspected Waveshare examples and xreef's Raspberry Pi library read
the processed data at the E22 UART. The Adafruit driver reads the radio
payload from the RFM95 FIFO. A host decoder for E22 radio payloads was
absent from the inspected examples; the decoder below was derived by
black-box test series on the actual E22-900T22S module.
[Waveshare example archive](https://www.waveshare.net/w/upload/6/68/SX126X_LoRa_HAT_Code.zip)
· [xreef Raspberry Pi receiver source](https://github.com/xreef/EByte_LoRa_E22_python_raspberrypi_library/blob/master/src/lora_e22.py)
· [RFM9x receive driver](../src/LoRaP2P.Radio.Rfm9x/Rfm9xRadio.cs)

## E22 over-the-air format

The E22-900T22S in transparent mode does not transmit the UART bytes unchanged.
It always adds an 8-byte header and XOR-obfuscates the payload with a module
key. This applies even with the default key `0x0000`: the default mask is
`0x12`, not zero. The module key is obfuscation, not authentication or
encryption.

For UART bytes `P[0..N-1]` (the COBS frame produced by
[`WaveshareFraming`](../src/LoRaP2P.Radio.Waveshare/WaveshareFraming.cs)), key
bytes `H = CRYPT_H` (register `0x07`) and `L = CRYPT_L` (register `0x08`),
network ID `NETID` (register `0x02`), address bytes `ADDH`/`ADDL` (registers
`0x00`/`0x01`), and `X = P[0] ^ ... ^ P[N-1]`, the over-the-air payload is:

```text
2C 12 (A0 ^ L ^ X) (01 ^ H ^ X) NETID ADDH ADDL N
(P[0] ^ M) ... (P[N-1] ^ M)
where M = 12 ^ H ^ L
```

The total LoRa payload is `8 + N` bytes; `N` is one byte and can be up to 240.
`CRYPT_H/CRYPT_L` are write-only and always read back as zero.

### Test series and verification

Chosen-plaintext tests with the Waveshare console and a raw RFM95 receiver
confirmed every field:

- Payloads of 1 to 20 bytes, all zeros, `00..13`, and mixed values showed the
  constant per-byte XOR mask and the length byte at offset 7.
- Changing `NETID`, `ADDH`, and `ADDL` moved exactly into header bytes 4, 5,
  and 6.
- Keys `0000`, `0001`, `0100`, `1234`, `00FF`, `FF00`, and `ABCD` changed the
  mask `12 ^ H ^ L` and header bytes 2 and 3 exactly as the formula predicts.
- The XOR checksum `X` was verified with payloads having different XOR values,
  including odd and even lengths and payloads containing zero bytes.
- Example with key `0000`, network/address `0000`: UART bytes
  `01 02 03 04 05` (`X = 01`) produced
  `2C 12 A1 00 00 00 00 05 13 10 11 16 17`.
- Example with key `1234` (`M = 34`): the same UART bytes produced
  `2C 12 95 12 00 00 00 05 35 36 37 30 31`.
- Example for console text `ping`: COBS UART frame
  `00 06 04 70 69 6E 67 00` with key `0000` produced
  `2C 12 B2 13 00 00 00 08 12 14 16 62 7B 7C 75 12`.

The matched Adafruit mixed-board profile is 868.125 MHz, SF11, BW500, CR 4/5,
sync word `84` (`0x54`), payload CRC on, explicit header, normal IQ, preamble
16 or more, and `LowDataRateOptimize` enabled.

### Host compatibility implementation

`src/LoRaP2P.Radio.Waveshare/E22WireFormat.cs` implements the framing above.
`E22CompatibilityRadio` wraps the RFM95 radio when the top-level
`E22Compatibility` object is present in the Adafruit configuration. On transmit
it applies the same COBS frame as the Waveshare driver, then adds the E22
header and XOR mask. On receive it validates the E22 header, decrypts the
payload, and decodes the COBS frame before handing the application payload to
the console and P2P layer. On the Waveshare side the temporary profile now
also writes `Address`, `NetworkId`, and `EncryptionKey` (registers `0x00` to
`0x02` and `0x07`/`0x08`).

## Bidirectional mixed-board result

The sync-word cause of the earlier one-way failure was isolated by a code-driven
scan. The E22 air-rate code `011` (4.8 kbps) maps to SF8/BW250 and allowed a
49-value sync-word scan with short frames. The E22 emitted its UART payload
for the contiguous SX1276 sync-word block `0x51` through `0x57`; the matching
value is `0x54`. The E22 receiver expects the SX1262 sync word `0x5444`
(equivalent to SX1276 `SyncWord` `84`). SX1276 `0x34` had only worked for
RFM95 reception of E22 packets because the SX1276 sync matcher is tolerant and
shares a nibble with `0x5444`; the E22 receiver rejected RFM95 TX with `0x34`.
Replaying the same over-the-air bytes with `SyncWord` `84` immediately produced
E22 UART output, and the original 2.4 kbps profile works bidirectionally.

Hardware result on the two test Pis with `SyncWord` `84`:

- Waveshare to Adafruit: `send text ping` from the Waveshare console produced
  `RxDone: 70696E67` on the Adafruit console with valid CRC, RSSI −39 dBm,
  SNR 8.50 dB.
- Adafruit to Waveshare: `send text ping` from the Adafruit console produced
  `Waveshare UART packet: 70696E67` on the Waveshare console.
- With `E22Compatibility.EncryptionKey` set to `0x1234` on both sides,
  Waveshare `send text hallo` produced `RxDone: 68616C6C6F` on Adafruit, and
  Adafruit `send text ping` produced `Waveshare UART packet: 70696E67`.

The Adafruit console validates the mixed-board radio profile when
`E22Compatibility` is present and rejects a missing `SyncWord` `84` or other
mismatched profile values before opening the radio.

Use the [two-device P2P acceptance plan](p2p/test-and-operations.md#6-hardware-acceptance-with-two-devices)
for a compatible pair. The compatibility validation passed the Release build,
156 hardware-free NUnit tests, and the self-contained `linux-arm64` publish.
