using System;
using System.Collections.Generic;

namespace ProtocolStudio.Core
{
    public enum Endianness { Big, Little }

    public enum FieldKind { Unsigned, Signed, Float, Bool, Bytes, String, Enum, Checksum }

    public enum ChecksumAlgorithm { Sum8, Xor8, Crc8, Crc16Ccitt, Crc16Modbus, Crc32 }

    public enum Severity { Info, Warning, Error }

    /// <summary>A problem found while parsing or validating a definition.</summary>
    public sealed class Diagnostic
    {
        public Diagnostic(Severity severity, int line, string message)
        {
            Severity = severity;
            Line = line;
            Message = message;
        }

        public Severity Severity { get; private set; }

        /// <summary>1-based line number, or 0 when the problem is not tied to a line.</summary>
        public int Line { get; private set; }

        public string Message { get; private set; }

        public override string ToString()
        {
            string where = Line > 0 ? "line " + Line + ": " : string.Empty;
            return Severity + " " + where + Message;
        }
    }

    public sealed class EnumMember
    {
        public EnumMember(string name, ulong value, int line)
        {
            Name = name;
            Value = value;
            Line = line;
        }

        public string Name { get; private set; }
        public ulong Value { get; private set; }
        public int Line { get; private set; }
    }

    public sealed class EnumDefinition
    {
        public EnumDefinition()
        {
            Members = new List<EnumMember>();
        }

        public string Name { get; set; }
        public int BitWidth { get; set; }
        public int Line { get; set; }
        public List<EnumMember> Members { get; private set; }

        public EnumMember FindMember(string name)
        {
            foreach (EnumMember m in Members)
            {
                if (string.Equals(m.Name, name, StringComparison.Ordinal)) return m;
            }
            return null;
        }

        public EnumMember FindMember(ulong value)
        {
            foreach (EnumMember m in Members)
            {
                if (m.Value == value) return m;
            }
            return null;
        }
    }

    public sealed class FieldDefinition
    {
        public FieldDefinition()
        {
            Scale = 1.0;
        }

        public string Name { get; set; }
        public int Line { get; set; }
        public FieldKind Kind { get; set; }

        /// <summary>Width of the field in bits (bytes[n] and string[n] use n * 8).</summary>
        public int BitWidth { get; set; }

        /// <summary>Length for bytes[n] and string[n].</summary>
        public int ArrayLength { get; set; }

        public string EnumName { get; set; }
        public EnumDefinition Enum { get; set; }
        public ChecksumAlgorithm Checksum { get; set; }
        public string ChecksumFrom { get; set; }
        public int ChecksumFromBitOffset { get; set; }

        public string ConstText { get; set; }
        public bool HasConst { get; set; }
        public ulong ConstRaw { get; set; }

        public double Scale { get; set; }
        public double Offset { get; set; }
        public string Unit { get; set; }
        public string Description { get; set; }

        /// <summary>Explicit per-field byte order, if one was written.</summary>
        public Endianness? EndianOverride { get; set; }

        /// <summary>Effective byte order (set by the analyzer).</summary>
        public Endianness Endian { get; set; }

        /// <summary>Offset from the start of the message in bits (set by the analyzer).</summary>
        public int BitOffset { get; set; }

        public bool HasScale
        {
            get { return Scale != 1.0 || Offset != 0.0; }
        }

        public bool IsNumeric
        {
            get { return Kind == FieldKind.Unsigned || Kind == FieldKind.Signed; }
        }

        /// <summary>Reserved/padding fields are named "_" or start with "reserved".</summary>
        public bool IsReserved
        {
            get { return Name == "_" || (Name != null && Name.StartsWith("reserved", StringComparison.Ordinal)); }
        }

        /// <summary>True when multi-byte little-endian ordering applies to this field.</summary>
        public bool IsLittleEndianWire
        {
            get { return Endian == Endianness.Little && BitWidth >= 16 && BitWidth % 8 == 0; }
        }

        public string TypeText
        {
            get
            {
                switch (Kind)
                {
                    case FieldKind.Unsigned: return "u" + BitWidth;
                    case FieldKind.Signed: return "i" + BitWidth;
                    case FieldKind.Float: return "f" + BitWidth;
                    case FieldKind.Bool: return "bool";
                    case FieldKind.Bytes: return "bytes[" + ArrayLength + "]";
                    case FieldKind.String: return "string[" + ArrayLength + "]";
                    case FieldKind.Enum: return EnumName;
                    case FieldKind.Checksum: return ChecksumKeyword(Checksum);
                    default: return "?";
                }
            }
        }

        public static string ChecksumKeyword(ChecksumAlgorithm algorithm)
        {
            switch (algorithm)
            {
                case ChecksumAlgorithm.Sum8: return "sum8";
                case ChecksumAlgorithm.Xor8: return "xor8";
                case ChecksumAlgorithm.Crc8: return "crc8";
                case ChecksumAlgorithm.Crc16Ccitt: return "crc16";
                case ChecksumAlgorithm.Crc16Modbus: return "crc16modbus";
                default: return "crc32";
            }
        }
    }

    public sealed class MessageDefinition
    {
        public MessageDefinition()
        {
            Fields = new List<FieldDefinition>();
        }

        public string Name { get; set; }
        public string Description { get; set; }
        public int Line { get; set; }
        public List<FieldDefinition> Fields { get; private set; }
        public int TotalBits { get; set; }

        public int TotalBytes
        {
            get { return TotalBits / 8; }
        }

        public FieldDefinition FindField(string name)
        {
            foreach (FieldDefinition f in Fields)
            {
                if (string.Equals(f.Name, name, StringComparison.Ordinal)) return f;
            }
            return null;
        }
    }

    public sealed class ProtocolDefinition
    {
        public ProtocolDefinition()
        {
            Name = "Protocol";
            Endian = Endianness.Big;
            Enums = new List<EnumDefinition>();
            Messages = new List<MessageDefinition>();
        }

        public string Name { get; set; }
        public bool NameDeclared { get; set; }
        public string Version { get; set; }
        public Endianness Endian { get; set; }
        public List<EnumDefinition> Enums { get; private set; }
        public List<MessageDefinition> Messages { get; private set; }

        public EnumDefinition FindEnum(string name)
        {
            foreach (EnumDefinition e in Enums)
            {
                if (string.Equals(e.Name, name, StringComparison.Ordinal)) return e;
            }
            return null;
        }

        public MessageDefinition FindMessage(string name)
        {
            foreach (MessageDefinition m in Messages)
            {
                if (string.Equals(m.Name, name, StringComparison.Ordinal)) return m;
            }
            return null;
        }
    }

    public sealed class ParseResult
    {
        public ParseResult(ProtocolDefinition definition, List<Diagnostic> diagnostics)
        {
            Definition = definition;
            Diagnostics = diagnostics;
        }

        public ProtocolDefinition Definition { get; private set; }
        public List<Diagnostic> Diagnostics { get; private set; }

        public bool HasErrors
        {
            get { return ErrorCount > 0; }
        }

        public int ErrorCount
        {
            get { return Count(Severity.Error); }
        }

        public int WarningCount
        {
            get { return Count(Severity.Warning); }
        }

        private int Count(Severity severity)
        {
            int n = 0;
            foreach (Diagnostic d in Diagnostics)
            {
                if (d.Severity == severity) n++;
            }
            return n;
        }
    }
}
