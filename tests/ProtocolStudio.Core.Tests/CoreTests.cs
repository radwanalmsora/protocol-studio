using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProtocolStudio.Core;
using ProtocolStudio.Runtime;
using Xunit;

namespace ProtocolStudio.Core.Tests
{
    public class ChecksumTests
    {
        private static readonly byte[] Check = Encoding.ASCII.GetBytes("123456789");

        [Theory]
        [InlineData("Crc8", 0xF4UL)]
        [InlineData("Crc16Ccitt", 0x29B1UL)]
        [InlineData("Crc16Modbus", 0x4B37UL)]
        [InlineData("Crc32", 0xCBF43926UL)]
        public void StandardCheckValues(string kindName, ulong expected)
        {
            ChecksumKind kind = (ChecksumKind)Enum.Parse(typeof(ChecksumKind), kindName);
            Assert.Equal(expected, Checksums.Compute(kind, Check, 0, Check.Length));
        }

        [Fact]
        public void SumAndXor()
        {
            byte[] data = { 1, 2, 3 };
            Assert.Equal(6UL, Checksums.Compute(ChecksumKind.Sum8, data, 0, 3));
            Assert.Equal(0UL, Checksums.Compute(ChecksumKind.Xor8, data, 0, 3));
        }
    }

    public class HexTests
    {
        [Fact]
        public void ParsesCommonFormats()
        {
            byte[] data;
            string error;
            Assert.True(HexUtil.TryParse("AA 10 0x20, 5", out data, out error));
            Assert.Equal(new byte[] { 0xAA, 0x10, 0x20, 0x05 }, data);

            Assert.True(HexUtil.TryParse("aa:10:20", out data, out error));
            Assert.Equal(new byte[] { 0xAA, 0x10, 0x20 }, data);

            Assert.True(HexUtil.TryParse("aa1020", out data, out error));
            Assert.Equal(new byte[] { 0xAA, 0x10, 0x20 }, data);
        }

        [Fact]
        public void RejectsBadHex()
        {
            byte[] data;
            string error;
            Assert.False(HexUtil.TryParse("AA XY", out data, out error));
            Assert.False(HexUtil.TryParse("AAB", out data, out error));
        }

        [Fact]
        public void ParsesLinesAndSkipsComments()
        {
            List<ParsedPacket> packets = HexUtil.ParseLines("# capture\r\nAA 10\r\n\r\n01 02 03\r\n");
            Assert.Equal(2, packets.Count);
            Assert.Equal(2, packets[0].Data.Length);
            Assert.Equal(3, packets[1].Data.Length);
        }
    }

    public class ParserTests
    {
        private static ParseResult Parse(string text)
        {
            return ProtocolParser.Parse(text);
        }

        private static string Errors(ParseResult r)
        {
            return string.Join(Environment.NewLine, r.Diagnostics.Select(d => d.ToString()));
        }

        [Theory]
        [InlineData("SensorLink.pstudio")]
        [InlineData("MotorController.pstudio")]
        public void BundledSamplesAreValid(string name)
        {
            ParseResult r = Parse(Samples.Load(name));
            Assert.False(r.HasErrors, Errors(r));
        }

        [Fact]
        public void ComputesLayout()
        {
            ParseResult r = Parse(Samples.Load("SensorLink.pstudio"));
            MessageDefinition telemetry = r.Definition.FindMessage("Telemetry");
            Assert.NotNull(telemetry);
            Assert.Equal(15 * 8, telemetry.TotalBits);
            Assert.Equal(32, telemetry.FindField("temperature").BitOffset);
            Assert.Equal(104, telemetry.FindField("crc").BitOffset);
        }

        [Fact]
        public void ReportsSizeNotMultipleOfEight()
        {
            ParseResult r = Parse("protocol P\nmessage A {\n  x u3\n}\n");
            Assert.True(r.HasErrors);
            Assert.Contains(r.Diagnostics, d => d.Severity == Severity.Error && d.Message.Contains("multiple of 8"));
        }

        [Fact]
        public void ReportsMisalignedWideField()
        {
            ParseResult r = Parse("protocol P\nmessage A {\n  a u4\n  b u16\n  c u4\n}\n");
            Assert.Contains(r.Diagnostics, d => d.Severity == Severity.Error && d.Message.Contains("byte boundary"));
        }

        [Fact]
        public void ReportsUnknownTypeAndDuplicateField()
        {
            ParseResult r = Parse("protocol P\nmessage A {\n  a Nope\n  b u8\n  b u8\n}\n");
            Assert.Contains(r.Diagnostics, d => d.Message.Contains("Unknown type 'Nope'"));
            Assert.Contains(r.Diagnostics, d => d.Message.Contains("already has a field named 'b'"));
        }

        [Fact]
        public void ReportsConstOutOfRange()
        {
            ParseResult r = Parse("protocol P\nmessage A {\n  a u8 const=300\n}\n");
            Assert.Contains(r.Diagnostics, d => d.Severity == Severity.Error && d.Message.Contains("does not fit"));
        }

        [Fact]
        public void ReportsMissingClosingBrace()
        {
            ParseResult r = Parse("protocol P\nmessage A {\n  a u8\n");
            Assert.Contains(r.Diagnostics, d => d.Message.Contains("closing '}'"));
        }

        [Fact]
        public void WarnsAboutAmbiguousMessages()
        {
            string text = "protocol P\nmessage A {\n  id u8 const=1\n  x u8\n}\nmessage B {\n  id u8 const=1\n  y u8\n}\n";
            ParseResult r = Parse(text);
            Assert.False(r.HasErrors, Errors(r));
            Assert.Contains(r.Diagnostics, d => d.Severity == Severity.Warning && d.Message.Contains("cannot be told apart"));
        }

        [Fact]
        public void DistinctConstsAreNotAmbiguous()
        {
            string text = "protocol P\nmessage A {\n  id u8 const=1\n  x u8\n}\nmessage B {\n  id u8 const=2\n  y u8\n}\n";
            ParseResult r = Parse(text);
            Assert.DoesNotContain(r.Diagnostics, d => d.Message.Contains("cannot be told apart"));
        }
    }

    public class CodecTests
    {
        private static ProtocolDefinition Define(string text)
        {
            ParseResult r = ProtocolParser.Parse(text);
            Assert.False(r.HasErrors, string.Join("; ", r.Diagnostics.Select(d => d.ToString())));
            return r.Definition;
        }

        [Fact]
        public void BigEndianConstant()
        {
            ProtocolDefinition def = Define("protocol P\nendian big\nmessage M {\n  v u16 const=0x1234\n}\n");
            Assert.Equal(new byte[] { 0x12, 0x34 }, SampleBuilder.Build(def, def.Messages[0], SampleKind.Typical));
        }

        [Fact]
        public void LittleEndianConstant()
        {
            ProtocolDefinition def = Define("protocol P\nendian little\nmessage M {\n  v u16 const=0x1234\n}\n");
            Assert.Equal(new byte[] { 0x34, 0x12 }, SampleBuilder.Build(def, def.Messages[0], SampleKind.Typical));
        }

        [Fact]
        public void BitFieldsArePackedMostSignificantBitFirst()
        {
            ProtocolDefinition def = Define("protocol P\nmessage B {\n  a u3 const=5\n  b u5 const=3\n}\n");
            Assert.Equal(new byte[] { 0xA3 }, SampleBuilder.Build(def, def.Messages[0], SampleKind.Typical));
        }

        [Fact]
        public void EverySampleRoundTrips()
        {
            foreach (string name in Samples.Names)
            {
                ProtocolDefinition def = Define(Samples.Load(name));
                foreach (MessageDefinition m in def.Messages)
                {
                    foreach (SampleKind kind in new[] { SampleKind.Typical, SampleKind.Minimum, SampleKind.Maximum })
                    {
                        byte[] packet = SampleBuilder.Build(def, m, kind);
                        Assert.Equal(m.TotalBytes, packet.Length);

                        IList<DecodeResult> ranked = PacketAnalyzer.Analyze(def, packet);
                        Assert.Equal(m.Name, ranked[0].Message.Name);
                        Assert.True(ranked[0].IsExactMatch, name + "/" + m.Name + ": " + string.Join("; ", ranked[0].Problems));
                    }
                }
            }
        }

        [Fact]
        public void CorruptedChecksumIsReported()
        {
            ProtocolDefinition def = Define(Samples.Load("SensorLink.pstudio"));
            MessageDefinition m = def.FindMessage("Command");
            byte[] packet = SampleBuilder.Build(def, m, SampleKind.Typical);
            packet[4] ^= 0xFF;

            DecodeResult r = PacketCodec.Decode(def, m, packet);
            Assert.False(r.IsExactMatch);
            Assert.True(r.MatchesLayout);
            Assert.Contains(r.Problems, p => p.Contains("Checksum"));
        }

        [Fact]
        public void WrongLengthIsReported()
        {
            ProtocolDefinition def = Define(Samples.Load("SensorLink.pstudio"));
            MessageDefinition m = def.FindMessage("Ack");
            DecodeResult r = PacketCodec.Decode(def, m, new byte[] { 0xAA, 0x30 });
            Assert.False(r.LengthOk);
            Assert.Contains(r.Problems, p => p.StartsWith("Too short"));
        }

        [Fact]
        public void ScaledValuesAreShownInEngineeringUnits()
        {
            ProtocolDefinition def = Define("protocol P\nmessage M {\n  t i16 scale=0.01 unit=\"C\"\n}\n");
            MessageDefinition m = def.Messages[0];
            DecodeResult r = PacketCodec.Decode(def, m, new byte[] { 0x09, 0x26 }); // 2342
            Assert.StartsWith("23.42 C", r.Fields[0].Value);
        }

        [Fact]
        public void NegativeSignedValuesAreDecoded()
        {
            ProtocolDefinition def = Define("protocol P\nmessage M {\n  t i8\n}\n");
            DecodeResult r = PacketCodec.Decode(def, def.Messages[0], new byte[] { 0xFF });
            Assert.Equal("-1", r.Fields[0].Value);
        }
    }

    public class GeneratorTests
    {
        private static ProtocolDefinition Sample(string name)
        {
            return ProtocolParser.Parse(Samples.Load(name)).Definition;
        }

        [Theory]
        [InlineData("SensorLink.pstudio")]
        [InlineData("MotorController.pstudio")]
        public void GeneratesBalancedCSharp(string sample)
        {
            ProtocolDefinition def = Sample(sample);
            IList<GeneratedFile> files = CSharpGenerator.Generate(def, new CSharpOptions());
            Assert.Equal(2, files.Count);

            foreach (GeneratedFile file in files)
            {
                Assert.Equal(file.Content.Count(c => c == '{'), file.Content.Count(c => c == '}'));
            }

            string code = files[0].Content;
            foreach (MessageDefinition m in def.Messages)
            {
                Assert.Contains("public sealed partial class " + NameUtil.ToPascal(m.Name), code);
            }
            Assert.Contains("TryParse", code);
            Assert.Contains("ToBytes", code);
            Assert.Contains("Decoder", code);
        }

        [Fact]
        public void RuntimeCanBeOmitted()
        {
            ProtocolDefinition def = Sample("SensorLink.pstudio");
            IList<GeneratedFile> files = CSharpGenerator.Generate(def, new CSharpOptions { IncludeRuntime = false });
            Assert.Single(files);
        }

        [Fact]
        public void MarkdownMentionsEveryMessage()
        {
            ProtocolDefinition def = Sample("SensorLink.pstudio");
            string md = MarkdownGenerator.Generate(def).Content;
            foreach (MessageDefinition m in def.Messages)
            {
                Assert.Contains("### " + m.Name, md);
            }
        }

        [Theory]
        [InlineData("telemetry_data", "TelemetryData")]
        [InlineData("crc", "Crc")]
        [InlineData("2fast", "_2fast")]
        public void PascalCase(string input, string expected)
        {
            Assert.Equal(expected, NameUtil.ToPascal(input));
        }
    }
}
