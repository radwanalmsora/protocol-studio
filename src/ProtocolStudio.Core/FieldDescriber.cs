using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProtocolStudio.Core
{
    /// <summary>Builds the short "details" text shown next to a field in the UI and in generated documentation.</summary>
    public static class FieldDescriber
    {
        public static string Describe(FieldDefinition f)
        {
            var parts = new List<string>();

            if (f.HasConst)
            {
                parts.Add("constant " + ConstText(f));
            }
            if (f.Kind == FieldKind.Enum && f.Enum != null && !f.HasConst)
            {
                parts.Add("enum " + f.Enum.Name);
            }
            if (f.IsNumeric && f.HasScale)
            {
                parts.Add("value = raw x " + f.Scale.ToString("G10", CultureInfo.InvariantCulture)
                    + (f.Offset != 0.0 ? " + " + f.Offset.ToString("G10", CultureInfo.InvariantCulture) : string.Empty));
            }
            if (!string.IsNullOrEmpty(f.Unit))
            {
                parts.Add("unit " + f.Unit);
            }
            if (f.Kind == FieldKind.Checksum)
            {
                int startByte = f.ChecksumFromBitOffset / 8;
                int to = f.BitOffset / 8 - 1;
                parts.Add("covers bytes " + startByte + ".." + to);
            }
            if (f.IsLittleEndianWire)
            {
                parts.Add("little-endian");
            }
            if (!string.IsNullOrEmpty(f.Description))
            {
                parts.Add(f.Description);
            }

            return string.Join("; ", parts);
        }

        private static string ConstText(FieldDefinition f)
        {
            if (f.Kind == FieldKind.Enum && f.Enum != null)
            {
                EnumMember member = f.Enum.FindMember(f.ConstRaw);
                if (member != null) return member.Name;
            }
            if (f.Kind == FieldKind.Bool) return f.ConstRaw != 0 ? "true" : "false";
            if (f.Kind == FieldKind.Signed)
            {
                return NumberParser.SignExtend(f.ConstRaw, f.BitWidth).ToString(CultureInfo.InvariantCulture);
            }
            return "0x" + f.ConstRaw.ToString("X" + ((f.BitWidth + 3) / 4).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }
    }
}
