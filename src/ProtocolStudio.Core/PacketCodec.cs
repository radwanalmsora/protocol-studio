using System;
using System.Collections.Generic;
using System.Globalization;
using ProtocolStudio.Runtime;

namespace ProtocolStudio.Core
{
    /// <summary>One field of a decoded packet.</summary>
    public sealed class DecodedField
    {
        public FieldDefinition Field { get; set; }
        public int BitOffset { get; set; }
        public ulong Raw { get; set; }

        /// <summary>Human-readable value, for example "23.5 C" or "Running".</summary>
        public string Value { get; set; }

        /// <summary>Raw bits as hex, for example "0x0926".</summary>
        public string Hex { get; set; }

        public bool IsProblem { get; set; }
    }

    /// <summary>The outcome of trying to read a packet as one specific message.</summary>
    public sealed class DecodeResult
    {
        public DecodeResult(MessageDefinition message)
        {
            Message = message;
            Fields = new List<DecodedField>();
            Problems = new List<string>();
            LengthOk = true;
        }

        public MessageDefinition Message { get; private set; }
        public List<DecodedField> Fields { get; private set; }
        public List<string> Problems { get; private set; }
        public bool LengthOk { get; set; }
        public int ConstMismatches { get; set; }

        public bool IsExactMatch
        {
            get { return Problems.Count == 0; }
        }

        /// <summary>True when the length and every constant field match (a checksum may still be wrong).</summary>
        public bool MatchesLayout
        {
            get { return LengthOk && ConstMismatches == 0; }
        }

        /// <summary>Lower is better. Used to rank candidate messages.</summary>
        public int Score
        {
            get { return ConstMismatches * 10 + (LengthOk ? 0 : 5) + Problems.Count; }
        }
    }

    /// <summary>Value supplied for one field when encoding.</summary>
    public sealed class FieldInput
    {
        /// <summary>Raw bit pattern for integer, bool and enum fields.</summary>
        public ulong Raw { get; set; }

        /// <summary>Value for float fields.</summary>
        public double Number { get; set; }

        /// <summary>Bytes for bytes[n] fields.</summary>
        public byte[] Data { get; set; }

        /// <summary>Text for string[n] fields.</summary>
        public string Text { get; set; }
    }

    /// <summary>Decodes and encodes packets by interpreting a <see cref="MessageDefinition"/>.</summary>
    public static class PacketCodec
    {
        public static DecodeResult Decode(ProtocolDefinition def, MessageDefinition message, byte[] data)
        {
            if (def == null) throw new ArgumentNullException("def");
            if (message == null) throw new ArgumentNullException("message");
            if (data == null) data = new byte[0];

            var result = new DecodeResult(message);
            int availableBits = data.Length * 8;

            if (availableBits < message.TotalBits)
            {
                result.LengthOk = false;
                result.Problems.Add("Too short: " + message.Name + " needs " + message.TotalBytes + " bytes but the packet has " + data.Length + ".");
            }
            else if (availableBits > message.TotalBits)
            {
                result.LengthOk = false;
                int extra = data.Length - message.TotalBytes;
                result.Problems.Add("Too long: " + message.Name + " is " + message.TotalBytes + " bytes but the packet has " + extra + " extra byte" + (extra == 1 ? "." : "s."));
            }

            var reader = new BitReader(data, 0);

            foreach (FieldDefinition f in message.Fields)
            {
                var d = new DecodedField { Field = f, BitOffset = f.BitOffset };
                result.Fields.Add(d);

                if (f.BitOffset + f.BitWidth > availableBits)
                {
                    d.Value = "(missing)";
                    d.Hex = string.Empty;
                    d.IsProblem = true;
                    continue;
                }

                bool little = f.Endian == Endianness.Little;

                switch (f.Kind)
                {
                    case FieldKind.Unsigned:
                    {
                        d.Raw = reader.ReadUnsigned(f.BitWidth, little);
                        d.Hex = HexOf(d.Raw, f.BitWidth);
                        d.Value = FormatNumber(f, (double)d.Raw, d.Raw.ToString(CultureInfo.InvariantCulture));
                        CheckConst(result, d);
                        break;
                    }
                    case FieldKind.Signed:
                    {
                        d.Raw = reader.ReadUnsigned(f.BitWidth, little);
                        d.Hex = HexOf(d.Raw, f.BitWidth);
                        long signed = NumberParser.SignExtend(d.Raw, f.BitWidth);
                        d.Value = FormatNumber(f, (double)signed, signed.ToString(CultureInfo.InvariantCulture));
                        CheckConst(result, d);
                        break;
                    }
                    case FieldKind.Bool:
                    {
                        d.Raw = reader.ReadUnsigned(1, false);
                        d.Hex = HexOf(d.Raw, 1);
                        d.Value = d.Raw != 0 ? "true" : "false";
                        CheckConst(result, d);
                        break;
                    }
                    case FieldKind.Enum:
                    {
                        d.Raw = reader.ReadUnsigned(f.BitWidth, little);
                        d.Hex = HexOf(d.Raw, f.BitWidth);
                        EnumMember member = f.Enum != null ? f.Enum.FindMember(d.Raw) : null;
                        if (member != null)
                        {
                            d.Value = member.Name;
                        }
                        else
                        {
                            d.Value = "unknown (" + d.Raw.ToString(CultureInfo.InvariantCulture) + ")";
                            d.IsProblem = true;
                            result.Problems.Add("Field '" + f.Name + "' is " + d.Raw + ", which is not a value of enum " + f.EnumName + ".");
                        }
                        CheckConst(result, d);
                        break;
                    }
                    case FieldKind.Float:
                    {
                        if (f.BitWidth == 32)
                        {
                            float value = reader.ReadFloat(little);
                            d.Raw = unchecked((ulong)BitConverter.ToUInt32(BitConverter.GetBytes(value), 0));
                            d.Value = ((double)value).ToString("G7", CultureInfo.InvariantCulture) + UnitSuffix(f);
                        }
                        else
                        {
                            double value = reader.ReadDouble(little);
                            d.Raw = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
                            d.Value = value.ToString("G15", CultureInfo.InvariantCulture) + UnitSuffix(f);
                        }
                        d.Hex = HexOf(d.Raw, f.BitWidth);
                        break;
                    }
                    case FieldKind.Bytes:
                    {
                        byte[] bytes = reader.ReadBytes(f.ArrayLength);
                        d.Value = HexUtil.Format(bytes);
                        d.Hex = string.Empty;
                        break;
                    }
                    case FieldKind.String:
                    {
                        string text = reader.ReadAscii(f.ArrayLength);
                        d.Value = "\"" + text + "\"";
                        d.Hex = string.Empty;
                        break;
                    }
                    case FieldKind.Checksum:
                    {
                        d.Raw = reader.ReadUnsigned(f.BitWidth, little);
                        d.Hex = HexOf(d.Raw, f.BitWidth);
                        int startByte = f.ChecksumFromBitOffset / 8;
                        int count = f.BitOffset / 8 - startByte;
                        ulong expected = Checksums.Compute(ToKind(f.Checksum), data, startByte, count);
                        if (expected == d.Raw)
                        {
                            d.Value = d.Hex + "  OK";
                        }
                        else
                        {
                            d.IsProblem = true;
                            d.Value = d.Hex + "  MISMATCH (expected " + HexOf(expected, f.BitWidth) + ")";
                            result.Problems.Add("Checksum '" + f.Name + "' is " + d.Hex + " but the data gives " + HexOf(expected, f.BitWidth) + ".");
                        }
                        break;
                    }
                }
            }

            return result;
        }

        /// <summary>Builds a packet. Fields without an input use their constant, or zero.</summary>
        public static byte[] Encode(ProtocolDefinition def, MessageDefinition message, IDictionary<string, FieldInput> inputs)
        {
            if (def == null) throw new ArgumentNullException("def");
            if (message == null) throw new ArgumentNullException("message");

            var w = new BitWriter();

            foreach (FieldDefinition f in message.Fields)
            {
                FieldInput input = null;
                if (inputs != null) inputs.TryGetValue(f.Name, out input);
                bool little = f.Endian == Endianness.Little;

                switch (f.Kind)
                {
                    case FieldKind.Unsigned:
                    case FieldKind.Signed:
                    case FieldKind.Bool:
                    case FieldKind.Enum:
                    {
                        ulong raw = f.HasConst ? f.ConstRaw : (input != null ? input.Raw : 0UL);
                        w.WriteUnsigned(raw, f.BitWidth, little);
                        break;
                    }
                    case FieldKind.Float:
                    {
                        double number = input != null ? input.Number : 0.0;
                        if (f.BitWidth == 32) w.WriteFloat((float)number, little);
                        else w.WriteDouble(number, little);
                        break;
                    }
                    case FieldKind.Bytes:
                        w.WriteBytes(input != null ? input.Data : null, f.ArrayLength);
                        break;
                    case FieldKind.String:
                        w.WriteAscii(input != null ? input.Text : null, f.ArrayLength);
                        break;
                    case FieldKind.Checksum:
                    {
                        byte[] so_far = w.ToArray();
                        int startByte = f.ChecksumFromBitOffset / 8;
                        ulong sum = Checksums.Compute(ToKind(f.Checksum), so_far, startByte, so_far.Length - startByte);
                        w.WriteUnsigned(sum, f.BitWidth, little);
                        break;
                    }
                }
            }

            return w.ToArray();
        }

        internal static ChecksumKind ToKind(ChecksumAlgorithm algorithm)
        {
            switch (algorithm)
            {
                case ChecksumAlgorithm.Sum8: return ChecksumKind.Sum8;
                case ChecksumAlgorithm.Xor8: return ChecksumKind.Xor8;
                case ChecksumAlgorithm.Crc8: return ChecksumKind.Crc8;
                case ChecksumAlgorithm.Crc16Ccitt: return ChecksumKind.Crc16Ccitt;
                case ChecksumAlgorithm.Crc16Modbus: return ChecksumKind.Crc16Modbus;
                default: return ChecksumKind.Crc32;
            }
        }

        private static void CheckConst(DecodeResult result, DecodedField d)
        {
            FieldDefinition f = d.Field;
            if (!f.HasConst || d.Raw == f.ConstRaw) return;

            d.IsProblem = true;
            result.ConstMismatches++;
            result.Problems.Add("Field '" + f.Name + "' is " + d.Hex + " but the protocol requires " + HexOf(f.ConstRaw, f.BitWidth) + ".");
        }

        private static string HexOf(ulong raw, int bitWidth)
        {
            int digits = (bitWidth + 3) / 4;
            return "0x" + raw.ToString("X" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static string UnitSuffix(FieldDefinition f)
        {
            return string.IsNullOrEmpty(f.Unit) ? string.Empty : " " + f.Unit;
        }

        private static string FormatNumber(FieldDefinition f, double numeric, string plain)
        {
            if (!f.HasScale) return plain + UnitSuffix(f);
            double scaled = numeric * f.Scale + f.Offset;
            return scaled.ToString("G10", CultureInfo.InvariantCulture) + UnitSuffix(f) + "  (raw " + plain + ")";
        }
    }
}
