// Protocol Studio runtime helpers.
// This file is compiled into Protocol Studio itself AND emitted verbatim next to generated code,
// so it must stay self-contained and compatible with older C# language versions (C# 7.3).
using System;
using System.Text;

namespace ProtocolStudio.Runtime
{
    /// <summary>Checksum algorithms supported by Protocol Studio.</summary>
    internal enum ChecksumKind
    {
        Sum8,
        Xor8,
        Crc8,
        Crc16Ccitt,
        Crc16Modbus,
        Crc32
    }

    /// <summary>Reads bit-packed data. Bits are consumed most-significant-bit first.</summary>
    internal sealed class BitReader
    {
        private readonly byte[] _data;
        private readonly int _bitEnd;
        private int _bitPos;

        public BitReader(byte[] data, int byteOffset)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (byteOffset < 0 || byteOffset > data.Length) throw new ArgumentOutOfRangeException("byteOffset");
            _data = data;
            _bitPos = byteOffset * 8;
            _bitEnd = data.Length * 8;
        }

        public int BitPosition { get { return _bitPos; } }

        public int BitsRemaining { get { return _bitEnd - _bitPos; } }

        public void Skip(int bits)
        {
            if (bits < 0 || bits > _bitEnd - _bitPos) throw new InvalidOperationException("Not enough data.");
            _bitPos += bits;
        }

        public ulong ReadUnsigned(int bits, bool littleEndian)
        {
            if (bits < 1 || bits > 64) throw new ArgumentOutOfRangeException("bits");
            if (bits > _bitEnd - _bitPos) throw new InvalidOperationException("Not enough data.");

            if (bits >= 16 && bits % 8 == 0 && (_bitPos & 7) == 0)
            {
                int start = _bitPos >> 3;
                int count = bits / 8;
                ulong value = 0;
                if (littleEndian)
                {
                    for (int i = count - 1; i >= 0; i--)
                    {
                        value = (value << 8) | _data[start + i];
                    }
                }
                else
                {
                    for (int i = 0; i < count; i++)
                    {
                        value = (value << 8) | _data[start + i];
                    }
                }
                _bitPos += bits;
                return value;
            }

            return ReadBitsBigEndian(bits);
        }

        public long ReadSigned(int bits, bool littleEndian)
        {
            ulong raw = ReadUnsigned(bits, littleEndian);
            if (bits < 64 && (raw & (1UL << (bits - 1))) != 0)
            {
                raw |= ~0UL << bits;
            }
            return unchecked((long)raw);
        }

        public float ReadFloat(bool littleEndian)
        {
            uint raw = unchecked((uint)ReadUnsigned(32, littleEndian));
            return BitConverter.ToSingle(BitConverter.GetBytes(raw), 0);
        }

        public double ReadDouble(bool littleEndian)
        {
            ulong raw = ReadUnsigned(64, littleEndian);
            return BitConverter.Int64BitsToDouble(unchecked((long)raw));
        }

        public byte[] ReadBytes(int count)
        {
            if (count < 0 || count * 8 > _bitEnd - _bitPos) throw new InvalidOperationException("Not enough data.");
            byte[] result = new byte[count];
            for (int i = 0; i < count; i++)
            {
                result[i] = (byte)ReadBitsBigEndian(8);
            }
            return result;
        }

        public string ReadAscii(int count)
        {
            byte[] bytes = ReadBytes(count);
            int length = bytes.Length;
            while (length > 0 && bytes[length - 1] == 0) length--;
            return Encoding.ASCII.GetString(bytes, 0, length);
        }

        private ulong ReadBitsBigEndian(int bits)
        {
            ulong value = 0;
            for (int i = 0; i < bits; i++)
            {
                int byteIndex = _bitPos >> 3;
                int bitIndex = 7 - (_bitPos & 7);
                value = (value << 1) | (ulong)((_data[byteIndex] >> bitIndex) & 1);
                _bitPos++;
            }
            return value;
        }
    }

    /// <summary>Writes bit-packed data. Bits are emitted most-significant-bit first.</summary>
    internal sealed class BitWriter
    {
        private byte[] _buffer = new byte[32];
        private int _bitPos;

        public int BitPosition { get { return _bitPos; } }

        public void WriteUnsigned(ulong value, int bits, bool littleEndian)
        {
            if (bits < 1 || bits > 64) throw new ArgumentOutOfRangeException("bits");
            if (bits < 64) value &= (1UL << bits) - 1UL;

            if (littleEndian && bits >= 16 && bits % 8 == 0 && (_bitPos & 7) == 0)
            {
                int count = bits / 8;
                for (int i = 0; i < count; i++)
                {
                    WriteBitsBigEndian((value >> (8 * i)) & 0xFFUL, 8);
                }
                return;
            }

            WriteBitsBigEndian(value, bits);
        }

        public void WriteSigned(long value, int bits, bool littleEndian)
        {
            WriteUnsigned(unchecked((ulong)value), bits, littleEndian);
        }

        public void WriteFloat(float value, bool littleEndian)
        {
            WriteUnsigned(BitConverter.ToUInt32(BitConverter.GetBytes(value), 0), 32, littleEndian);
        }

        public void WriteDouble(double value, bool littleEndian)
        {
            WriteUnsigned(unchecked((ulong)BitConverter.DoubleToInt64Bits(value)), 64, littleEndian);
        }

        public void WriteBytes(byte[] data, int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = (data != null && i < data.Length) ? data[i] : (byte)0;
                WriteBitsBigEndian(b, 8);
            }
        }

        public void WriteAscii(string text, int count)
        {
            for (int i = 0; i < count; i++)
            {
                char c = (text != null && i < text.Length) ? text[i] : '\0';
                byte b = c < 128 ? (byte)c : (byte)'?';
                WriteBitsBigEndian(b, 8);
            }
        }

        public byte[] ToArray()
        {
            int length = (_bitPos + 7) / 8;
            byte[] result = new byte[length];
            Array.Copy(_buffer, result, length);
            return result;
        }

        private void WriteBitsBigEndian(ulong value, int bits)
        {
            int needed = (_bitPos + bits + 7) / 8;
            if (needed > _buffer.Length)
            {
                Array.Resize(ref _buffer, Math.Max(needed, _buffer.Length * 2));
            }

            for (int i = bits - 1; i >= 0; i--)
            {
                if (((value >> i) & 1UL) != 0)
                {
                    _buffer[_bitPos >> 3] |= (byte)(1 << (7 - (_bitPos & 7)));
                }
                _bitPos++;
            }
        }
    }

    /// <summary>Checksum and CRC implementations.</summary>
    internal static class Checksums
    {
        public static int WidthInBits(ChecksumKind kind)
        {
            switch (kind)
            {
                case ChecksumKind.Crc16Ccitt:
                case ChecksumKind.Crc16Modbus:
                    return 16;
                case ChecksumKind.Crc32:
                    return 32;
                default:
                    return 8;
            }
        }

        public static ulong Compute(ChecksumKind kind, byte[] data, int offset, int count)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || count < 0 || offset + count > data.Length) throw new ArgumentOutOfRangeException("count");
            int end = offset + count;

            switch (kind)
            {
                case ChecksumKind.Sum8:
                {
                    int sum = 0;
                    for (int i = offset; i < end; i++) sum += data[i];
                    return (ulong)(sum & 0xFF);
                }
                case ChecksumKind.Xor8:
                {
                    int x = 0;
                    for (int i = offset; i < end; i++) x ^= data[i];
                    return (ulong)x;
                }
                case ChecksumKind.Crc8:
                {
                    int crc = 0;
                    for (int i = offset; i < end; i++)
                    {
                        crc ^= data[i];
                        for (int k = 0; k < 8; k++)
                        {
                            crc = (crc & 0x80) != 0 ? ((crc << 1) ^ 0x07) & 0xFF : (crc << 1) & 0xFF;
                        }
                    }
                    return (ulong)crc;
                }
                case ChecksumKind.Crc16Ccitt:
                {
                    int crc = 0xFFFF;
                    for (int i = offset; i < end; i++)
                    {
                        crc ^= data[i] << 8;
                        for (int k = 0; k < 8; k++)
                        {
                            crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) & 0xFFFF : (crc << 1) & 0xFFFF;
                        }
                    }
                    return (ulong)crc;
                }
                case ChecksumKind.Crc16Modbus:
                {
                    int crc = 0xFFFF;
                    for (int i = offset; i < end; i++)
                    {
                        crc ^= data[i];
                        for (int k = 0; k < 8; k++)
                        {
                            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1;
                        }
                    }
                    return (ulong)crc;
                }
                case ChecksumKind.Crc32:
                {
                    uint crc = 0xFFFFFFFFu;
                    for (int i = offset; i < end; i++)
                    {
                        crc ^= data[i];
                        for (int k = 0; k < 8; k++)
                        {
                            crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
                        }
                    }
                    return (ulong)(crc ^ 0xFFFFFFFFu);
                }
                default:
                    throw new ArgumentOutOfRangeException("kind");
            }
        }
    }
}
