using System;

namespace ProtocolStudio.Core
{
    /// <summary>Parses integer literals (decimal, 0x hex, 0b binary) and range-checks them.</summary>
    public static class NumberParser
    {
        public static bool TryParseInteger(string text, out bool negative, out ulong magnitude)
        {
            negative = false;
            magnitude = 0;
            if (string.IsNullOrEmpty(text)) return false;

            int i = 0;
            if (text[0] == '-') { negative = true; i = 1; }
            else if (text[0] == '+') { i = 1; }

            int radix = 10;
            if (i + 1 < text.Length && text[i] == '0' && (text[i + 1] == 'x' || text[i + 1] == 'X')) { radix = 16; i += 2; }
            else if (i + 1 < text.Length && text[i] == '0' && (text[i + 1] == 'b' || text[i + 1] == 'B')) { radix = 2; i += 2; }

            bool any = false;
            ulong value = 0;
            for (; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '_') continue;
                int d = DigitValue(c);
                if (d < 0 || d >= radix) return false;
                if (value > (ulong.MaxValue - (ulong)d) / (ulong)radix) return false;
                value = value * (ulong)radix + (ulong)d;
                any = true;
            }

            magnitude = value;
            return any;
        }

        /// <summary>Converts a parsed literal to the raw bit pattern for a field, checking that it fits.</summary>
        public static bool TryToRaw(bool signed, int width, bool negative, ulong magnitude, out ulong raw)
        {
            raw = 0;
            ulong mask = Mask(width);
            unchecked
            {
                if (!signed)
                {
                    if (negative && magnitude != 0) return false;
                    if (magnitude > mask) return false;
                    raw = magnitude;
                    return true;
                }

                ulong half = 1UL << (width - 1);
                if (negative)
                {
                    if (magnitude > half) return false;
                    raw = (~magnitude + 1UL) & mask;
                    return true;
                }

                if (magnitude > half - 1UL) return false;
                raw = magnitude;
                return true;
            }
        }

        public static ulong Mask(int width)
        {
            return width >= 64 ? ulong.MaxValue : (1UL << width) - 1UL;
        }

        /// <summary>Sign-extends a raw bit pattern of the given width.</summary>
        public static long SignExtend(ulong raw, int width)
        {
            unchecked
            {
                if (width < 64 && (raw & (1UL << (width - 1))) != 0)
                {
                    raw |= ~0UL << width;
                }
                return (long)raw;
            }
        }

        private static int DigitValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return 10 + (c - 'a');
            if (c >= 'A' && c <= 'F') return 10 + (c - 'A');
            return -1;
        }
    }
}
