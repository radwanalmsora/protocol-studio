using System;
using System.Collections.Generic;
using System.Text;

namespace ProtocolStudio.Core
{
    public sealed class ParsedPacket
    {
        public int Line { get; set; }
        public byte[] Data { get; set; }
        public string Error { get; set; }
    }

    /// <summary>Hex formatting and tolerant hex parsing for packet captures.</summary>
    public static class HexUtil
    {
        public static string Format(byte[] data)
        {
            if (data == null || data.Length == 0) return string.Empty;
            var sb = new StringBuilder(data.Length * 3);
            for (int i = 0; i < data.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(data[i].ToString("X2"));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Parses text such as "AA 10 0x20, 05", "AA:10:20" or "aa1020". Separators may be spaces, commas, colons,
        /// semicolons or dashes.
        /// </summary>
        public static bool TryParse(string text, out byte[] data, out string error)
        {
            data = null;
            error = null;
            if (text == null) text = string.Empty;

            string normalized = text.Replace(',', ' ').Replace(':', ' ').Replace(';', ' ').Replace('-', ' ');
            string[] tokens = normalized.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var bytes = new List<byte>();

            foreach (string raw in tokens)
            {
                string token = raw;
                if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) token = token.Substring(2);
                if (token.Length == 0) continue;

                if (token.Length == 1) token = "0" + token;
                if (token.Length % 2 != 0)
                {
                    error = "'" + raw + "' has an odd number of hex digits.";
                    return false;
                }

                for (int i = 0; i < token.Length; i += 2)
                {
                    int hi = HexValue(token[i]);
                    int lo = HexValue(token[i + 1]);
                    if (hi < 0 || lo < 0)
                    {
                        error = "'" + raw + "' is not valid hex.";
                        return false;
                    }
                    bytes.Add((byte)(hi * 16 + lo));
                }
            }

            data = bytes.ToArray();
            return true;
        }

        /// <summary>Parses a capture where each non-empty line is one packet. '#' and '//' start comments.</summary>
        public static List<ParsedPacket> ParseLines(string text)
        {
            var result = new List<ParsedPacket>();
            if (string.IsNullOrEmpty(text)) return result;

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                byte[] data;
                string error;
                var packet = new ParsedPacket { Line = i + 1 };
                if (TryParse(line, out data, out error))
                {
                    if (data.Length == 0) continue;
                    packet.Data = data;
                }
                else
                {
                    packet.Error = error;
                }
                result.Add(packet);
            }
            return result;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return 10 + (c - 'a');
            if (c >= 'A' && c <= 'F') return 10 + (c - 'A');
            return -1;
        }
    }
}
