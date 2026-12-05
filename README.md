<p align="center">
  <img src="images/banner.png" alt="Protocol Studio" width="720">
</p>

# Protocol Studio for Visual Studio

Design binary communication protocols in plain text, see every bit on a live bit map, decode captured packets, and generate dependency-free C# parsers and Markdown documentation.

Built for firmware, IoT, robotics, industrial and fieldbus developers who keep a protocol spec in a Word file, a wiki page and three slightly different parsers. Protocol Studio makes **one text file the single source of truth**.

## Features

| | |
|---|---|
| **Definition language** | Small, readable `.pstudio` format with syntax highlighting. Enums, bit fields, signed and floating-point numbers, fixed-size byte arrays and strings, constants, scale/offset with units, per-field byte order. |
| **Live validation** | Errors and warnings as you type, with line numbers. Catches misaligned fields, messages that are not a whole number of bytes, out-of-range constants, duplicate names, and messages that cannot be told apart. |
| **Bit map** | Every message drawn byte by byte, bit by bit, with a field table. Follows the Visual Studio theme (light and dark). |
| **Packet analyzer** | Paste hex captures, one packet per line. Protocol Studio finds the matching message, decodes every field into engineering units, and verifies checksums. |
| **Sample packets** | Generates valid example packets (typical, minimum, maximum) with correct constants and CRCs. Great as firmware test vectors. |
| **C# generator** | Plain `TryParse` / `ToBytes` classes with no runtime dependency, plus an optional decoder that identifies the message type. |
| **Markdown docs** | Field tables and example packets, generated from the same definition. |
| **Checksums** | `sum8`, `xor8`, `crc8`, `crc16` (CCITT-FALSE), `crc16modbus`, `crc32`. |

## Quick start

1. Install the extension (see [Install](#install)).
2. Open **Tools → Protocol Studio → Open Protocol Studio**.
3. A sample protocol is loaded. Switch to **Bit Map**, **Packet Analyzer** and **Generate** to explore.
4. Save your own definition as `MyProtocol.pstudio` in your project and click **From active document** to load it.
5. On the **Generate** tab click **Generate**, then **Write files next to the definition**.

```text
protocol SensorLink
endian big

message Telemetry "Periodic reading sent by the sensor" {
  sync         u8     const=0xAA
  msg_id       u8     const=0x10
  battery_low  bool
  reserved     u7
  temperature  i16    scale=0.01 unit="C"
  crc          crc16  from=msg_id
}
```

Generated C# usage:

```csharp
byte[] bytes = new Telemetry { Temperature = 23.5 }.ToBytes();   // sync, id and CRC filled in

Telemetry t;
string error;
if (Telemetry.TryParse(bytes, out t, out error))
    Console.WriteLine(t.Temperature);                             // 23.5
```

The full language reference is in [docs/LANGUAGE.md](docs/LANGUAGE.md).

## Install

**From a build** — download `ProtocolStudio.vsix` from the latest [release](../../releases) or from the **Actions** run artifacts, close Visual Studio, and double-click the file.

**From the Marketplace** — see [docs/PUBLISHING.md](docs/PUBLISHING.md).

Requires Visual Studio 2022 (17.0) or newer, including Visual Studio 2026. Works with Community, Professional and Enterprise, on x64 and Arm64.

## Build it yourself

Everything is built by GitHub Actions (`.github/workflows/build.yml`):

1. Push this repository to GitHub.
2. Open the **Actions** tab → **Build VSIX** → latest run → download the **ProtocolStudio-vsix** artifact.
3. Push a tag such as `v1.0.0` to also publish the `.vsix` as a GitHub release.

Locally you need Visual Studio 2022+ with the *Visual Studio extension development* workload. Open `ProtocolStudio.sln`, set `ProtocolStudio.VS` as the startup project and press F5 to launch the experimental instance.

Unit tests for the engine run with `dotnet test tests/ProtocolStudio.Core.Tests`.

## Project layout

```
src/ProtocolStudio.Core    parser, validator, codec, generators (netstandard2.0, no VS dependency)
src/ProtocolStudio.VS      the Visual Studio extension: package, commands, tool window, grammar
tests/                     xUnit tests for the engine
samples/                   example .pstudio files
docs/                      language reference, publishing guide, Marketplace listing text
```

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for how the pieces fit together.

## Current limits (v1.0)

Honest list of what it does not do yet:

- Messages are **fixed size**. Variable-length payloads (a length field followed by that many bytes) are not supported yet.
- Strings are **ASCII**.
- The analyzer works on pasted hex. It does not read a serial port or network socket.
- Code generation targets **C#** only.

## Privacy

Protocol Studio runs entirely on your machine. It collects no telemetry and makes no network calls. See [PRIVACY.md](PRIVACY.md).

## License

[MIT](LICENSE) © 2026 Radwan Almsora
