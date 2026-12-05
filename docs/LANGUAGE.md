# Protocol Studio definition language (`.pstudio`)

A definition is a plain text file. Comments start with `#` or `//`. Names use English letters, digits and underscores.

```text
protocol <Name>
version <number>          # optional
endian big | little       # optional, default big

enum <Name> : <u8|u16|u32|...> {
  <Member> = <value>
}

message <Name> ["description"] {
  <field> <type> [attributes]
}
```

## Types

| Type | Meaning |
|---|---|
| `u1` … `u64` | Unsigned integer of that many **bits**. |
| `i1` … `i64` | Signed (two's complement) integer. |
| `bool` | One bit. |
| `f32`, `f64` | IEEE 754 floating point. |
| `bytes[n]` | `n` raw bytes. |
| `string[n]` | `n` bytes of ASCII text, padded with zero bytes. |
| `<EnumName>` | An enum declared in the same file. |
| `sum8`, `xor8`, `crc8`, `crc16`, `crc16modbus`, `crc32` | A checksum field (see below). |

## Attributes

| Attribute | Applies to | Meaning |
|---|---|---|
| `const=<value>` | integers, bool, enums | Fixed value. Written automatically, verified when parsing. Enums may use a member name. |
| `scale=<n>` `offset=<n>` | integers | Engineering value = `raw × scale + offset`. |
| `unit="C"` | any | Unit text shown in the analyzer and docs. |
| `desc="text"` | any | Description. A bare quoted string at the end of the line works too. |
| `endian=big\|little` (or `le` / `be`) | multi-byte fields | Overrides the byte order for one field. |
| `from=<field>` | checksums | First field covered by the checksum. Default: start of the message. |

## Bit and byte layout rules

1. Fields are laid out one after another with no gaps. Bits are packed **most-significant-bit first**.
2. Fields that are 16, 24, 32 … 64 bits wide (`u16`, `i32`, enums of those widths) must start on a **byte boundary**, and honour byte order.
3. `f32`, `f64`, `bytes`, `string` and checksums must start on a byte boundary.
4. Fields of 8 bits or fewer, and odd widths such as `u12`, may start anywhere. Odd widths above 8 bits are always packed most-significant-bit first, whatever the byte order.
5. The total size of a message must be a **whole number of bytes**. Add a `reserved` field for padding.

Fields named `_` or starting with `reserved` are padding: written as zero, ignored when reading, and hidden from generated classes.

## Checksums

The checksum covers all bytes from `from=` (or the message start) up to the checksum field. It is computed when building a packet and verified when parsing.

| Keyword | Width | Algorithm |
|---|---|---|
| `sum8` | 8 | Sum of bytes modulo 256 |
| `xor8` | 8 | XOR of bytes |
| `crc8` | 8 | CRC-8, polynomial 0x07, init 0 |
| `crc16` | 16 | CRC-16/CCITT-FALSE, polynomial 0x1021, init 0xFFFF |
| `crc16modbus` | 16 | CRC-16/MODBUS, polynomial 0xA001 (reflected), init 0xFFFF |
| `crc32` | 32 | CRC-32 (IEEE 802.3) |

Modbus sends the CRC low byte first, so use `crc16modbus endian=little`.

## Telling messages apart

The analyzer and the generated decoder identify a packet by its **size** and its **`const` fields**. Give every message a constant id. Protocol Studio warns when two messages have the same size and constants that never differ.

## Example

See [`samples/SensorLink.pstudio`](../samples/SensorLink.pstudio) (big-endian, enums, scaling, CRC-16) and [`samples/MotorController.pstudio`](../samples/MotorController.pstudio) (little-endian, bit fields, floats, strings, CRC-32).
