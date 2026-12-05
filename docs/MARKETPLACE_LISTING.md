# Visual Studio Marketplace listing — copy and paste

Use these texts on the **New Visual Studio Extension** page (https://marketplace.visualstudio.com/manage). Steps are in [PUBLISHING.md](PUBLISHING.md).

---

## 1. Upload

| Field | Value |
|---|---|
| File | `ProtocolStudio.vsix` (from the GitHub Actions artifact) |
| Page to use | **New extension → Visual Studio** (this is a Visual Studio IDE extension) |

## 2. Basic information

| Field | Value |
|---|---|
| **Name** | Protocol Studio |
| **Publisher** | Radwan Almsora |
| **Version** | 1.0.0 |
| **Short description** (one line) | Design binary protocols in plain text, see every bit, decode packets and generate C# parsers. |
| **Category** | Coding *(alternative: Documentation)* |
| **Pricing** | Free |
| **License** | MIT — https://github.com/RadwanAlmsora/protocol-studio/blob/main/LICENSE |
| **Repository** | https://github.com/RadwanAlmsora/protocol-studio |
| **Support / Issues** | https://github.com/RadwanAlmsora/protocol-studio/issues |
| **Getting started** | https://github.com/RadwanAlmsora/protocol-studio#quick-start |
| **Privacy policy** | https://github.com/RadwanAlmsora/protocol-studio/blob/main/PRIVACY.md |
| **Supported products** | Visual Studio 2022 (17.x) and Visual Studio 2026 (18.x) — Community, Professional, Enterprise — x64 and Arm64 |
| **Q&A** | Enabled |

> The repository URLs above are placeholders. Replace `RadwanAlmsora/protocol-studio` with your real GitHub path, and update the same URLs in `source.extension.vsixmanifest` before building.

## 3. Tags

```
protocol, binary, packet, bit field, serial, modbus, can bus, firmware, iot, embedded, code generator, crc, parser, hex, decoder
```

## 4. Icon and images

| Asset | File | Size |
|---|---|---|
| Extension icon | `src/ProtocolStudio.VS/Resources/icon.png` | 128 × 128 |
| Preview image | `src/ProtocolStudio.VS/Resources/preview.png` | 200 × 200 |
| Large logo | `images/logo-512.png` | 512 × 512 |
| Banner / social preview | `images/banner.png`, `images/social-preview.png` | 1280 × 640 |

Both small icons are already inside the `.vsix` and are picked up automatically.

**Screenshots:** take 3 screenshots from the running extension (PNG, about 1280 × 800) — *Bit Map*, *Packet Analyzer* and *Generate* — and add them to the listing. Use real screenshots; none are bundled because they cannot be produced without running Visual Studio.

## 5. Overview (paste into the description box, Markdown)

```markdown
# Protocol Studio

**Describe a binary protocol once. Get the bit map, the decoder, the C# code and the documentation.**

Firmware, IoT, robotics and industrial teams usually keep a protocol spec in a document and re-implement it by hand in every language and tool. Protocol Studio turns a short text file into the single source of truth, right inside Visual Studio.

## What you can do

- **Write protocols in plain text.** A small, readable language with enums, bit fields, signed and floating-point values, constants, scaling with units, and per-field byte order. Syntax highlighting included.
- **Catch mistakes as you type.** Misaligned fields, messages that are not a whole number of bytes, out-of-range constants, duplicate names and ambiguous messages are reported with line numbers.
- **See every bit.** A live bit map draws each message byte by byte, in your Visual Studio theme.
- **Decode captured packets.** Paste hex, one packet per line. Protocol Studio finds the matching message, shows every field in engineering units and verifies the checksum.
- **Generate test data.** Valid example packets (typical, minimum, maximum) with correct constants and CRCs.
- **Generate C#.** Plain classes with `TryParse` and `ToBytes`, plus an optional decoder. No runtime package required.
- **Generate documentation.** Markdown field tables and example packets from the same file.
- **Checksums built in.** sum8, xor8, crc8, crc16 (CCITT-FALSE), crc16 MODBUS and crc32.

## Example

    protocol SensorLink
    endian big

    message Telemetry "Periodic reading" {
      sync         u8     const=0xAA
      msg_id       u8     const=0x10
      battery_low  bool
      reserved     u7
      temperature  i16    scale=0.01 unit="C"
      crc          crc16  from=msg_id
    }

## Get started

1. Open **Tools → Protocol Studio → Open Protocol Studio**.
2. Pick a bundled sample or load your own `.pstudio` file.
3. Explore **Bit Map**, **Packet Analyzer** and **Generate**.

## Good to know

- Messages are fixed size in this version. Variable-length payloads are planned.
- Code generation targets C#.
- Everything runs locally. No telemetry, no network access.

Open source (MIT). Feedback and pull requests are welcome on GitHub.
```

## 6. Release notes (1.0.0)

```
First release: definition language with live validation, bit map, packet analyzer,
sample packet builder, C# and Markdown generators, six checksum algorithms.
```

## 7. Questions the Marketplace form may ask

| Question | Answer |
|---|---|
| Does the extension collect data? | No. |
| Does it need network access? | No. |
| Does it require admin rights? | No. |
| Does it modify Visual Studio settings? | No. It adds a Tools menu and one tool window. |
| Does it include third-party code? | No. |
