using System;
using System.Collections.Generic;
using System.Text;

namespace ProtocolStudio.Core
{
    internal enum TokenKind { Ident, Number, String, Symbol }

    internal sealed class Token
    {
        public Token(TokenKind kind, string text, int column)
        {
            Kind = kind;
            Text = text;
            Column = column;
        }

        public TokenKind Kind { get; private set; }
        public string Text { get; private set; }
        public int Column { get; private set; }

        public bool IsSymbol(string symbol)
        {
            return Kind == TokenKind.Symbol && Text == symbol;
        }
    }

    /// <summary>Splits one line of a definition into tokens. Comments start with '#' or '//'.</summary>
    internal static class Lexer
    {
        public static List<Token> Tokenize(string line, int lineNo, List<Diagnostic> diagnostics)
        {
            var tokens = new List<Token>();
            int i = 0;
            int n = line.Length;

            while (i < n)
            {
                char c = line[i];

                if (c == ' ' || c == '\t') { i++; continue; }
                if (c == '#') break;
                if (c == '/' && i + 1 < n && line[i + 1] == '/') break;

                if (NameUtil.IsAsciiLetterOrUnderscore(c))
                {
                    int start = i;
                    while (i < n && (NameUtil.IsAsciiLetterOrUnderscore(line[i]) || IsDigit(line[i]))) i++;
                    tokens.Add(new Token(TokenKind.Ident, line.Substring(start, i - start), start));
                    continue;
                }

                if (IsDigit(c) || ((c == '-' || c == '+') && i + 1 < n &&
                    (IsDigit(line[i + 1]) || (line[i + 1] == '.' && i + 2 < n && IsDigit(line[i + 2])))))
                {
                    int start = i;
                    i = ScanNumber(line, i);
                    tokens.Add(new Token(TokenKind.Number, line.Substring(start, i - start), start));
                    continue;
                }

                if (c == '"')
                {
                    int start = i;
                    i++;
                    var sb = new StringBuilder();
                    bool closed = false;
                    while (i < n)
                    {
                        char d = line[i];
                        if (d == '\\' && i + 1 < n)
                        {
                            char e = line[i + 1];
                            if (e == '"' || e == '\\') sb.Append(e);
                            else if (e == 'n') sb.Append(' ');
                            else { sb.Append(d); sb.Append(e); }
                            i += 2;
                            continue;
                        }
                        if (d == '"') { closed = true; i++; break; }
                        sb.Append(d);
                        i++;
                    }
                    if (!closed)
                    {
                        diagnostics.Add(new Diagnostic(Severity.Error, lineNo, "Unterminated string. Add a closing quote."));
                    }
                    tokens.Add(new Token(TokenKind.String, sb.ToString(), start));
                    continue;
                }

                if ("{}[]=:,".IndexOf(c) >= 0)
                {
                    tokens.Add(new Token(TokenKind.Symbol, c.ToString(), i));
                    i++;
                    continue;
                }

                diagnostics.Add(new Diagnostic(Severity.Error, lineNo,
                    "Unexpected character '" + c + "'. Names must use English letters, digits and underscores."));
                i++;
            }

            return tokens;
        }

        private static int ScanNumber(string line, int i)
        {
            int n = line.Length;
            if (line[i] == '-' || line[i] == '+') i++;

            if (i + 1 < n && line[i] == '0' && (line[i + 1] == 'x' || line[i + 1] == 'X'))
            {
                i += 2;
                while (i < n && (IsHex(line[i]) || line[i] == '_')) i++;
                return i;
            }

            if (i + 1 < n && line[i] == '0' && (line[i + 1] == 'b' || line[i + 1] == 'B'))
            {
                i += 2;
                while (i < n && (line[i] == '0' || line[i] == '1' || line[i] == '_')) i++;
                return i;
            }

            while (i < n && (IsDigit(line[i]) || line[i] == '_')) i++;

            if (i + 1 < n && line[i] == '.' && IsDigit(line[i + 1]))
            {
                i++;
                while (i < n && IsDigit(line[i])) i++;
            }

            if (i < n && (line[i] == 'e' || line[i] == 'E'))
            {
                int j = i + 1;
                if (j < n && (line[j] == '+' || line[j] == '-')) j++;
                if (j < n && IsDigit(line[j]))
                {
                    i = j;
                    while (i < n && IsDigit(line[i])) i++;
                }
            }

            return i;
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        private static bool IsHex(char c)
        {
            return IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }
    }
}
