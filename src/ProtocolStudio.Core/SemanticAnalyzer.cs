using System;
using System.Collections.Generic;

namespace ProtocolStudio.Core
{
    /// <summary>
    /// Validates a parsed definition and fills in derived data: bit offsets, effective byte order,
    /// resolved enums, constant values and checksum ranges.
    /// </summary>
    internal static class SemanticAnalyzer
    {
        public static void Analyze(ProtocolDefinition def, List<Diagnostic> diagnostics)
        {
            if (!def.NameDeclared)
            {
                diagnostics.Add(new Diagnostic(Severity.Warning, 0, "No 'protocol <Name>' line found. The name 'Protocol' will be used."));
            }

            if (def.Messages.Count == 0 && diagnostics.Count == 0)
            {
                diagnostics.Add(new Diagnostic(Severity.Info, 0, "This definition does not contain any messages yet."));
            }

            CheckEnums(def, diagnostics);
            CheckTopLevelNames(def, diagnostics);

            foreach (MessageDefinition m in def.Messages)
            {
                AnalyzeMessage(def, m, diagnostics);
            }

            CheckAmbiguity(def, diagnostics);
        }

        // ------------------------------------------------------------------ enums

        private static void CheckEnums(ProtocolDefinition def, List<Diagnostic> diagnostics)
        {
            foreach (EnumDefinition e in def.Enums)
            {
                if (e.Members.Count == 0)
                {
                    Error(diagnostics, e.Line, "Enum '" + e.Name + "' needs at least one member.");
                }

                ulong max = NumberParser.Mask(e.BitWidth);
                var names = new HashSet<string>(StringComparer.Ordinal);
                var pascal = new HashSet<string>(StringComparer.Ordinal);
                var values = new HashSet<ulong>();

                foreach (EnumMember member in e.Members)
                {
                    if (!names.Add(member.Name))
                    {
                        Error(diagnostics, member.Line, "Enum '" + e.Name + "' already has a member named '" + member.Name + "'.");
                    }
                    else if (!pascal.Add(NameUtil.ToPascal(member.Name)))
                    {
                        Error(diagnostics, member.Line, "Member '" + member.Name + "' would produce the same C# name as another member of '" + e.Name + "'.");
                    }

                    if (member.Value > max)
                    {
                        Error(diagnostics, member.Line, "Value " + member.Value + " of '" + member.Name + "' does not fit in u" + e.BitWidth + ".");
                    }

                    if (!values.Add(member.Value))
                    {
                        Warning(diagnostics, member.Line, "Value " + member.Value + " is used by more than one member of '" + e.Name + "'.");
                    }
                }
            }
        }

        private static void CheckTopLevelNames(ProtocolDefinition def, List<Diagnostic> diagnostics)
        {
            var used = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (EnumDefinition e in def.Enums)
            {
                Register(used, NameUtil.ToPascal(e.Name), "enum '" + e.Name + "'", e.Line, diagnostics);
            }
            foreach (MessageDefinition m in def.Messages)
            {
                Register(used, NameUtil.ToPascal(m.Name), "message '" + m.Name + "'", m.Line, diagnostics);
            }
        }

        private static void Register(Dictionary<string, string> used, string key, string what, int line, List<Diagnostic> diagnostics)
        {
            string existing;
            if (used.TryGetValue(key, out existing))
            {
                Error(diagnostics, line, "The name of " + what + " collides with " + existing + " (both become '" + key + "' in C#).");
            }
            else
            {
                used[key] = what;
            }
        }

        // ------------------------------------------------------------------ messages

        private static void AnalyzeMessage(ProtocolDefinition def, MessageDefinition m, List<Diagnostic> diagnostics)
        {
            if (m.Fields.Count == 0)
            {
                Error(diagnostics, m.Line, "Message '" + m.Name + "' has no fields.");
                m.TotalBits = 0;
                return;
            }

            int bit = 0;
            var byName = new Dictionary<string, FieldDefinition>(StringComparer.Ordinal);
            var pascalNames = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (FieldDefinition f in m.Fields)
            {
                f.Endian = f.EndianOverride.HasValue ? f.EndianOverride.Value : def.Endian;

                if (f.Kind == FieldKind.Enum)
                {
                    EnumDefinition e = def.FindEnum(f.EnumName);
                    if (e == null)
                    {
                        Error(diagnostics, f.Line, "Unknown type '" + f.EnumName + "' for field '" + f.Name +
                            "'. Use u8, i16, f32, bool, bytes[n], string[n], a checksum such as crc16, or declare an enum with that name.");
                        f.BitWidth = 8;
                    }
                    else
                    {
                        f.Enum = e;
                        f.BitWidth = e.BitWidth;
                    }
                }

                f.BitOffset = bit;
                CheckAlignment(m, f, diagnostics);

                if (!f.IsReserved)
                {
                    if (byName.ContainsKey(f.Name))
                    {
                        Error(diagnostics, f.Line, "Message '" + m.Name + "' already has a field named '" + f.Name + "'.");
                    }
                    else
                    {
                        byName[f.Name] = f;
                        string pascal = NameUtil.ToPascal(f.Name);
                        string other;
                        if (pascalNames.TryGetValue(pascal, out other))
                        {
                            Error(diagnostics, f.Line, "Fields '" + other + "' and '" + f.Name + "' would both become '" + pascal + "' in C#.");
                        }
                        else
                        {
                            pascalNames[pascal] = f.Name;
                        }
                    }
                }

                ResolveConst(f, diagnostics);

                if (f.Kind == FieldKind.Checksum)
                {
                    ResolveChecksumRange(m, f, byName, diagnostics);
                }
                else if (f.ChecksumFrom != null)
                {
                    Warning(diagnostics, f.Line, "'from' only applies to checksum fields and is ignored here.");
                }

                if (f.Kind == FieldKind.Float && f.HasScale)
                {
                    Warning(diagnostics, f.Line, "scale and offset are ignored for floating-point fields.");
                }

                if ((f.Kind == FieldKind.Bytes || f.Kind == FieldKind.String || f.Kind == FieldKind.Bool || f.Kind == FieldKind.Checksum || f.Kind == FieldKind.Enum)
                    && f.HasScale)
                {
                    Warning(diagnostics, f.Line, "scale and offset only apply to integer fields and are ignored for " + f.TypeText + ".");
                }

                bit += f.BitWidth;
            }

            m.TotalBits = bit;

            if (bit % 8 != 0)
            {
                int missing = 8 - (bit % 8);
                Error(diagnostics, m.Line, "Message '" + m.Name + "' is " + bit + " bits long. Its size must be a multiple of 8 bits ("
                    + missing + " more bit" + (missing == 1 ? " is" : "s are") + " needed, for example a 'reserved u" + missing + "' field).");
            }
        }

        private static void CheckAlignment(MessageDefinition m, FieldDefinition f, List<Diagnostic> diagnostics)
        {
            bool aligned = f.BitOffset % 8 == 0;
            bool needsAlignment =
                f.Kind == FieldKind.Float || f.Kind == FieldKind.Bytes || f.Kind == FieldKind.String || f.Kind == FieldKind.Checksum ||
                ((f.Kind == FieldKind.Unsigned || f.Kind == FieldKind.Signed || f.Kind == FieldKind.Enum) && f.BitWidth >= 16 && f.BitWidth % 8 == 0);

            if (needsAlignment && !aligned)
            {
                Error(diagnostics, f.Line, "Field '" + f.Name + "' (" + f.TypeText + ") must start on a byte boundary, but it starts at bit "
                    + f.BitOffset + " of '" + m.Name + "'. Add padding bits before it.");
            }

            if (f.EndianOverride == Endianness.Little && f.BitWidth > 8 && f.BitWidth % 8 != 0)
            {
                Warning(diagnostics, f.Line, "Byte order is ignored for " + f.BitWidth + "-bit fields; they are always packed most-significant-bit first.");
            }
        }

        private static void ResolveConst(FieldDefinition f, List<Diagnostic> diagnostics)
        {
            if (f.ConstText == null) return;

            switch (f.Kind)
            {
                case FieldKind.Unsigned:
                case FieldKind.Signed:
                {
                    bool negative;
                    ulong magnitude;
                    ulong raw;
                    if (!NumberParser.TryParseInteger(f.ConstText, out negative, out magnitude))
                    {
                        Error(diagnostics, f.Line, "const value '" + f.ConstText + "' is not a valid integer.");
                        return;
                    }
                    if (!NumberParser.TryToRaw(f.Kind == FieldKind.Signed, f.BitWidth, negative, magnitude, out raw))
                    {
                        Error(diagnostics, f.Line, "const value " + f.ConstText + " does not fit in " + f.TypeText + ".");
                        return;
                    }
                    f.HasConst = true;
                    f.ConstRaw = raw;
                    return;
                }

                case FieldKind.Bool:
                {
                    if (f.ConstText == "true" || f.ConstText == "1") { f.HasConst = true; f.ConstRaw = 1; return; }
                    if (f.ConstText == "false" || f.ConstText == "0") { f.HasConst = true; f.ConstRaw = 0; return; }
                    Error(diagnostics, f.Line, "const for a bool must be true, false, 0 or 1.");
                    return;
                }

                case FieldKind.Enum:
                {
                    if (f.Enum == null) return;
                    EnumMember member = f.Enum.FindMember(f.ConstText);
                    if (member == null)
                    {
                        bool negative;
                        ulong magnitude;
                        if (NumberParser.TryParseInteger(f.ConstText, out negative, out magnitude) && !negative)
                        {
                            member = f.Enum.FindMember(magnitude);
                        }
                    }
                    if (member == null)
                    {
                        Error(diagnostics, f.Line, "const '" + f.ConstText + "' is not a member of enum '" + f.Enum.Name + "'.");
                        return;
                    }
                    f.HasConst = true;
                    f.ConstRaw = member.Value;
                    return;
                }

                default:
                    Error(diagnostics, f.Line, "const is not supported for " + f.TypeText + " fields.");
                    return;
            }
        }

        private static void ResolveChecksumRange(MessageDefinition m, FieldDefinition f, Dictionary<string, FieldDefinition> earlier, List<Diagnostic> diagnostics)
        {
            f.ChecksumFromBitOffset = 0;

            if (f.ChecksumFrom != null)
            {
                FieldDefinition source;
                if (!earlier.TryGetValue(f.ChecksumFrom, out source) || ReferenceEquals(source, f))
                {
                    Error(diagnostics, f.Line, "Checksum 'from' refers to '" + f.ChecksumFrom + "', which is not an earlier field of '" + m.Name + "'.");
                    return;
                }
                if (source.BitOffset % 8 != 0)
                {
                    Error(diagnostics, f.Line, "Checksum 'from' field '" + source.Name + "' must start on a byte boundary.");
                    return;
                }
                f.ChecksumFromBitOffset = source.BitOffset;
            }

            if (f.BitOffset % 8 == 0 && (f.BitOffset - f.ChecksumFromBitOffset) / 8 <= 0)
            {
                Error(diagnostics, f.Line, "The checksum '" + f.Name + "' does not cover any bytes. Place it after the data it protects.");
            }
        }

        // ------------------------------------------------------------------ ambiguity

        private static void CheckAmbiguity(ProtocolDefinition def, List<Diagnostic> diagnostics)
        {
            int count = def.Messages.Count;
            if (count < 2) return;

            var patterns = new List<Dictionary<int, bool>>();
            foreach (MessageDefinition m in def.Messages)
            {
                patterns.Add(BuildConstPattern(m));
            }

            for (int a = 0; a < count; a++)
            {
                for (int b = a + 1; b < count; b++)
                {
                    MessageDefinition ma = def.Messages[a];
                    MessageDefinition mb = def.Messages[b];
                    if (ma.TotalBits == 0 || ma.TotalBits != mb.TotalBits) continue;
                    if (ConstPatternsConflict(patterns[a], patterns[b])) continue;

                    Warning(diagnostics, mb.Line, "Messages '" + ma.Name + "' and '" + mb.Name + "' have the same size and their constant fields never differ, " +
                        "so a packet cannot be told apart. Add a const field such as a message id.");
                }
            }
        }

        private static Dictionary<int, bool> BuildConstPattern(MessageDefinition m)
        {
            var bits = new Dictionary<int, bool>();
            foreach (FieldDefinition f in m.Fields)
            {
                if (!f.HasConst) continue;
                for (int k = 0; k < f.BitWidth; k++)
                {
                    bool value;
                    if (f.IsLittleEndianWire)
                    {
                        int byteIndex = k / 8;
                        int bitInByte = k % 8;
                        value = (((f.ConstRaw >> (8 * byteIndex)) >> (7 - bitInByte)) & 1UL) != 0;
                    }
                    else
                    {
                        value = ((f.ConstRaw >> (f.BitWidth - 1 - k)) & 1UL) != 0;
                    }
                    bits[f.BitOffset + k] = value;
                }
            }
            return bits;
        }

        private static bool ConstPatternsConflict(Dictionary<int, bool> a, Dictionary<int, bool> b)
        {
            foreach (KeyValuePair<int, bool> pair in a)
            {
                bool other;
                if (b.TryGetValue(pair.Key, out other) && other != pair.Value) return true;
            }
            return false;
        }

        private static void Error(List<Diagnostic> diagnostics, int line, string message)
        {
            diagnostics.Add(new Diagnostic(Severity.Error, line, message));
        }

        private static void Warning(List<Diagnostic> diagnostics, int line, string message)
        {
            diagnostics.Add(new Diagnostic(Severity.Warning, line, message));
        }
    }
}
