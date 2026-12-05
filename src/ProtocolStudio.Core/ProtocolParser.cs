using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProtocolStudio.Core
{
    /// <summary>
    /// Parses the Protocol Studio definition language (.pstudio) into a <see cref="ProtocolDefinition"/>
    /// and validates it. See docs/LANGUAGE.md for the grammar.
    /// </summary>
    public static class ProtocolParser
    {
        public static ParseResult Parse(string text)
        {
            var impl = new Impl();
            return impl.Run(text ?? string.Empty);
        }

        private enum Context { Top, Enum, Message }

        private sealed class Impl
        {
            private readonly ProtocolDefinition _def = new ProtocolDefinition();
            private readonly List<Diagnostic> _diagnostics = new List<Diagnostic>();
            private Context _context = Context.Top;
            private bool _awaitBrace;
            private int _blockLine;
            private EnumDefinition _enum;
            private MessageDefinition _message;
            private ulong _nextEnumValue;

            public ParseResult Run(string text)
            {
                string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    int lineNo = i + 1;
                    List<Token> tokens = Lexer.Tokenize(lines[i], lineNo, _diagnostics);
                    if (tokens.Count == 0) continue;
                    HandleLine(tokens, lineNo);
                }

                if (_context != Context.Top)
                {
                    Error(_blockLine, "This block is missing its closing '}'.");
                }

                SemanticAnalyzer.Analyze(_def, _diagnostics);
                return new ParseResult(_def, _diagnostics);
            }

            private void Error(int line, string message)
            {
                _diagnostics.Add(new Diagnostic(Severity.Error, line, message));
            }

            private void Warning(int line, string message)
            {
                _diagnostics.Add(new Diagnostic(Severity.Warning, line, message));
            }

            private void HandleLine(List<Token> tokens, int line)
            {
                if (_awaitBrace)
                {
                    _awaitBrace = false;
                    if (tokens.Count == 1 && tokens[0].IsSymbol("{")) return;
                    Error(line, "Expected '{' to open the block.");
                }

                switch (_context)
                {
                    case Context.Top: HandleTop(tokens, line); break;
                    case Context.Enum: HandleEnumBody(tokens, line); break;
                    default: HandleMessageBody(tokens, line); break;
                }
            }

            // ---------------------------------------------------------------- top level

            private void HandleTop(List<Token> tokens, int line)
            {
                Token first = tokens[0];
                if (first.IsSymbol("}"))
                {
                    Error(line, "Unexpected '}'. There is no open block to close.");
                    return;
                }

                if (first.Kind != TokenKind.Ident)
                {
                    Error(line, "Unexpected '" + first.Text + "'. Expected 'protocol', 'version', 'endian', 'enum' or 'message'.");
                    return;
                }

                switch (first.Text)
                {
                    case "protocol":
                        if (tokens.Count != 2 || tokens[1].Kind != TokenKind.Ident)
                        {
                            Error(line, "Expected: protocol <Name>");
                            return;
                        }
                        if (_def.NameDeclared) Warning(line, "The protocol name is declared more than once.");
                        _def.Name = tokens[1].Text;
                        _def.NameDeclared = true;
                        break;

                    case "version":
                        if (tokens.Count != 2)
                        {
                            Error(line, "Expected: version <number>");
                            return;
                        }
                        _def.Version = tokens[1].Text;
                        break;

                    case "endian":
                        if (tokens.Count != 2 || (tokens[1].Text != "big" && tokens[1].Text != "little"))
                        {
                            Error(line, "Expected: endian big   or   endian little");
                            return;
                        }
                        _def.Endian = tokens[1].Text == "little" ? Endianness.Little : Endianness.Big;
                        break;

                    case "enum":
                        ParseEnumHeader(tokens, line);
                        break;

                    case "message":
                        ParseMessageHeader(tokens, line);
                        break;

                    default:
                        Error(line, "Unexpected '" + first.Text + "'. Expected 'protocol', 'version', 'endian', 'enum' or 'message'.");
                        break;
                }
            }

            private void ParseEnumHeader(List<Token> tokens, int line)
            {
                _context = Context.Enum;
                _blockLine = line;
                _enum = null;
                _nextEnumValue = 0;

                if (tokens.Count < 4 || tokens[1].Kind != TokenKind.Ident || !tokens[2].IsSymbol(":") || tokens[3].Kind != TokenKind.Ident)
                {
                    Error(line, "Expected: enum <Name> : <u8|u16|u32|...> {");
                    _awaitBrace = !tokens[tokens.Count - 1].IsSymbol("{");
                    return;
                }

                bool signed;
                int width;
                if (!TypeSyntax.TryParseIntegerType(tokens[3].Text, out signed, out width) || signed)
                {
                    Error(line, "The enum's underlying type must be unsigned, such as u8, u16 or u32.");
                    _awaitBrace = !tokens[tokens.Count - 1].IsSymbol("{");
                    return;
                }

                _enum = new EnumDefinition { Name = tokens[1].Text, BitWidth = width, Line = line };
                _def.Enums.Add(_enum);

                if (tokens.Count == 4) _awaitBrace = true;
                else if (tokens.Count != 5 || !tokens[4].IsSymbol("{")) Error(line, "Expected '{' at the end of the enum header.");
            }

            private void ParseMessageHeader(List<Token> tokens, int line)
            {
                _context = Context.Message;
                _blockLine = line;
                _message = null;

                if (tokens.Count < 2 || tokens[1].Kind != TokenKind.Ident)
                {
                    Error(line, "Expected: message <Name> {");
                    _awaitBrace = !tokens[tokens.Count - 1].IsSymbol("{");
                    return;
                }

                _message = new MessageDefinition { Name = tokens[1].Text, Line = line };
                _def.Messages.Add(_message);

                int i = 2;
                if (i < tokens.Count && tokens[i].Kind == TokenKind.String)
                {
                    _message.Description = tokens[i].Text;
                    i++;
                }

                if (i == tokens.Count) _awaitBrace = true;
                else if (i != tokens.Count - 1 || !tokens[i].IsSymbol("{")) Error(line, "Expected '{' at the end of the message header.");
            }

            // ---------------------------------------------------------------- enum body

            private void HandleEnumBody(List<Token> tokens, int line)
            {
                int i = 0;
                while (i < tokens.Count)
                {
                    Token t = tokens[i];

                    if (t.IsSymbol("}"))
                    {
                        _context = Context.Top;
                        _enum = null;
                        if (i != tokens.Count - 1) Error(line, "Unexpected text after '}'.");
                        return;
                    }

                    if (t.IsSymbol(",")) { i++; continue; }

                    if (t.Kind != TokenKind.Ident)
                    {
                        Error(line, "Expected an enum member name but found '" + t.Text + "'.");
                        return;
                    }

                    string name = t.Text;
                    ulong value = _nextEnumValue;
                    i++;

                    if (i < tokens.Count && tokens[i].IsSymbol("="))
                    {
                        if (i + 1 >= tokens.Count || tokens[i + 1].Kind != TokenKind.Number)
                        {
                            Error(line, "Expected a number after '=' for enum member '" + name + "'.");
                            return;
                        }

                        bool negative;
                        ulong magnitude;
                        if (!NumberParser.TryParseInteger(tokens[i + 1].Text, out negative, out magnitude) || (negative && magnitude != 0))
                        {
                            Error(line, "Enum member '" + name + "' needs a non-negative integer value.");
                            return;
                        }
                        value = magnitude;
                        i += 2;
                    }

                    if (_enum != null) _enum.Members.Add(new EnumMember(name, value, line));
                    _nextEnumValue = value + 1UL;
                }
            }

            // ---------------------------------------------------------------- message body

            private void HandleMessageBody(List<Token> tokens, int line)
            {
                if (tokens[0].IsSymbol("}"))
                {
                    _context = Context.Top;
                    _message = null;
                    if (tokens.Count != 1) Error(line, "Unexpected text after '}'.");
                    return;
                }

                if (tokens[0].Kind != TokenKind.Ident || tokens.Count < 2 || tokens[1].Kind != TokenKind.Ident)
                {
                    Error(line, "Expected a field: <name> <type> [attributes]   for example:  temperature i16 scale=0.01 unit=\"C\"");
                    return;
                }

                var field = new FieldDefinition { Name = tokens[0].Text, Line = line };
                string typeName = tokens[1].Text;
                int i = 2;
                int? arrayLength = null;

                if (i < tokens.Count && tokens[i].IsSymbol("["))
                {
                    int length;
                    if (i + 2 < tokens.Count && tokens[i + 1].Kind == TokenKind.Number && tokens[i + 2].IsSymbol("]")
                        && int.TryParse(tokens[i + 1].Text, NumberStyles.None, CultureInfo.InvariantCulture, out length)
                        && length >= 1 && length <= 65535)
                    {
                        arrayLength = length;
                        i += 3;
                    }
                    else
                    {
                        Error(line, "Expected an array length between 1 and 65535, for example bytes[8].");
                        return;
                    }
                }

                if (!ApplyType(field, typeName, arrayLength, line)) return;

                while (i < tokens.Count)
                {
                    Token t = tokens[i];

                    if (t.Kind == TokenKind.String)
                    {
                        field.Description = t.Text;
                        i++;
                        continue;
                    }

                    if (t.Kind == TokenKind.Ident && (t.Text == "le" || t.Text == "be"))
                    {
                        field.EndianOverride = t.Text == "le" ? Endianness.Little : Endianness.Big;
                        i++;
                        continue;
                    }

                    if (t.Kind == TokenKind.Ident && i + 2 < tokens.Count && tokens[i + 1].IsSymbol("=")
                        && tokens[i + 2].Kind != TokenKind.Symbol)
                    {
                        ApplyAttribute(field, t.Text, tokens[i + 2], line);
                        i += 3;
                        continue;
                    }

                    Error(line, "Unexpected '" + t.Text + "'. Attributes look like key=value, for example const=0xAA.");
                    i++;
                }

                if (_message != null) _message.Fields.Add(field);
            }

            private bool ApplyType(FieldDefinition field, string typeName, int? arrayLength, int line)
            {
                bool isArrayType = typeName == "bytes" || typeName == "string";
                if (arrayLength.HasValue && !isArrayType)
                {
                    Error(line, "Only 'bytes' and 'string' take a [length]. Use a wider integer type for numbers.");
                    return false;
                }

                switch (typeName)
                {
                    case "bool":
                        field.Kind = FieldKind.Bool;
                        field.BitWidth = 1;
                        return true;
                    case "f32":
                        field.Kind = FieldKind.Float;
                        field.BitWidth = 32;
                        return true;
                    case "f64":
                        field.Kind = FieldKind.Float;
                        field.BitWidth = 64;
                        return true;
                    case "bytes":
                    case "string":
                        if (!arrayLength.HasValue)
                        {
                            Error(line, "'" + typeName + "' needs a length, for example " + typeName + "[8].");
                            return false;
                        }
                        field.Kind = typeName == "bytes" ? FieldKind.Bytes : FieldKind.String;
                        field.ArrayLength = arrayLength.Value;
                        field.BitWidth = arrayLength.Value * 8;
                        return true;
                    case "sum8": return Checksum(field, ChecksumAlgorithm.Sum8, 8);
                    case "xor8": return Checksum(field, ChecksumAlgorithm.Xor8, 8);
                    case "crc8": return Checksum(field, ChecksumAlgorithm.Crc8, 8);
                    case "crc16": return Checksum(field, ChecksumAlgorithm.Crc16Ccitt, 16);
                    case "crc16modbus": return Checksum(field, ChecksumAlgorithm.Crc16Modbus, 16);
                    case "crc32": return Checksum(field, ChecksumAlgorithm.Crc32, 32);
                }

                bool signed;
                int width;
                if (TypeSyntax.LooksLikeIntegerType(typeName))
                {
                    if (!TypeSyntax.TryParseIntegerType(typeName, out signed, out width))
                    {
                        Error(line, "The bit width in '" + typeName + "' must be between 1 and 64.");
                        return false;
                    }
                    field.Kind = signed ? FieldKind.Signed : FieldKind.Unsigned;
                    field.BitWidth = width;
                    return true;
                }

                field.Kind = FieldKind.Enum;
                field.EnumName = typeName;
                return true;
            }

            private static bool Checksum(FieldDefinition field, ChecksumAlgorithm algorithm, int width)
            {
                field.Kind = FieldKind.Checksum;
                field.Checksum = algorithm;
                field.BitWidth = width;
                return true;
            }

            private void ApplyAttribute(FieldDefinition field, string key, Token value, int line)
            {
                switch (key)
                {
                    case "const":
                        field.ConstText = value.Text;
                        break;
                    case "scale":
                    {
                        double scale;
                        if (!TryDouble(value.Text, out scale) || scale == 0.0)
                            Error(line, "scale must be a non-zero number.");
                        else
                            field.Scale = scale;
                        break;
                    }
                    case "offset":
                    {
                        double offset;
                        if (!TryDouble(value.Text, out offset))
                            Error(line, "offset must be a number.");
                        else
                            field.Offset = offset;
                        break;
                    }
                    case "unit":
                        field.Unit = value.Text;
                        break;
                    case "desc":
                        field.Description = value.Text;
                        break;
                    case "endian":
                        if (value.Text == "big") field.EndianOverride = Endianness.Big;
                        else if (value.Text == "little") field.EndianOverride = Endianness.Little;
                        else Error(line, "endian must be big or little.");
                        break;
                    case "from":
                        field.ChecksumFrom = value.Text;
                        break;
                    default:
                        Error(line, "Unknown attribute '" + key + "'. Valid attributes: const, scale, offset, unit, desc, endian, from.");
                        break;
                }
            }

            private static bool TryDouble(string text, out double value)
            {
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    return !double.IsNaN(value) && !double.IsInfinity(value);
                }
                return false;
            }
        }
    }

    internal static class TypeSyntax
    {
        /// <summary>True for names shaped like u8, i16, u12 (even if the width is out of range).</summary>
        public static bool LooksLikeIntegerType(string name)
        {
            if (name == null || name.Length < 2) return false;
            if (name[0] != 'u' && name[0] != 'i') return false;
            for (int i = 1; i < name.Length; i++)
            {
                if (name[i] < '0' || name[i] > '9') return false;
            }
            return true;
        }

        public static bool TryParseIntegerType(string name, out bool signed, out int width)
        {
            signed = false;
            width = 0;
            if (!LooksLikeIntegerType(name)) return false;
            signed = name[0] == 'i';
            if (name.Length > 3) return false;
            width = int.Parse(name.Substring(1), CultureInfo.InvariantCulture);
            return width >= 1 && width <= 64;
        }
    }
}
