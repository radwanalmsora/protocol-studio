using System;
using System.Collections.Generic;

namespace ProtocolStudio.Core
{
    public enum SampleKind { Typical, Minimum, Maximum }

    public sealed class TestVector
    {
        public TestVector(string label, byte[] bytes)
        {
            Label = label;
            Bytes = bytes;
        }

        public string Label { get; private set; }
        public byte[] Bytes { get; private set; }

        public string Hex
        {
            get { return HexUtil.Format(Bytes); }
        }
    }

    /// <summary>Creates valid example packets (with correct constants and checksums) from a definition.</summary>
    public static class SampleBuilder
    {
        public static byte[] Build(ProtocolDefinition def, MessageDefinition message, SampleKind kind)
        {
            var inputs = new Dictionary<string, FieldInput>(StringComparer.Ordinal);
            foreach (FieldDefinition f in message.Fields)
            {
                inputs[f.Name] = MakeInput(f, kind);
            }
            return PacketCodec.Encode(def, message, inputs);
        }

        /// <summary>
        /// Typical, minimum and maximum packets, plus one packet per field with that field at its maximum.
        /// Useful as test data for firmware and parsers.
        /// </summary>
        public static IList<TestVector> BuildVectors(ProtocolDefinition def, MessageDefinition message)
        {
            var vectors = new List<TestVector>();
            vectors.Add(new TestVector("typical values", Build(def, message, SampleKind.Typical)));
            vectors.Add(new TestVector("all fields at minimum", Build(def, message, SampleKind.Minimum)));
            vectors.Add(new TestVector("all fields at maximum", Build(def, message, SampleKind.Maximum)));

            foreach (FieldDefinition target in message.Fields)
            {
                if (vectors.Count >= 24) break;
                if (target.HasConst || target.Kind == FieldKind.Checksum || target.IsReserved) continue;

                var inputs = new Dictionary<string, FieldInput>(StringComparer.Ordinal);
                foreach (FieldDefinition f in message.Fields)
                {
                    inputs[f.Name] = MakeInput(f, ReferenceEquals(f, target) ? SampleKind.Maximum : SampleKind.Typical);
                }
                vectors.Add(new TestVector(target.Name + " at maximum", PacketCodec.Encode(def, message, inputs)));
            }

            return vectors;
        }

        private static FieldInput MakeInput(FieldDefinition f, SampleKind kind)
        {
            var input = new FieldInput();
            ulong mask = NumberParser.Mask(f.BitWidth);

            switch (f.Kind)
            {
                case FieldKind.Unsigned:
                    if (kind == SampleKind.Typical) input.Raw = Math.Min(mask, 42UL);
                    else if (kind == SampleKind.Maximum) input.Raw = mask;
                    else input.Raw = 0;
                    break;

                case FieldKind.Signed:
                {
                    ulong positiveMax = (1UL << (f.BitWidth - 1)) - 1UL;
                    if (kind == SampleKind.Typical) input.Raw = Math.Min(positiveMax, 42UL);
                    else if (kind == SampleKind.Maximum) input.Raw = positiveMax;
                    else input.Raw = 1UL << (f.BitWidth - 1);
                    break;
                }

                case FieldKind.Bool:
                    input.Raw = kind == SampleKind.Minimum ? 0UL : 1UL;
                    break;

                case FieldKind.Enum:
                    if (f.Enum != null && f.Enum.Members.Count > 0)
                    {
                        EnumMember pick = f.Enum.Members[0];
                        if (kind == SampleKind.Maximum) pick = f.Enum.Members[f.Enum.Members.Count - 1];
                        input.Raw = pick.Value;
                    }
                    break;

                case FieldKind.Float:
                    input.Number = kind == SampleKind.Typical ? 1.5 : (kind == SampleKind.Maximum ? 100.0 : 0.0);
                    break;

                case FieldKind.Bytes:
                {
                    byte[] data = new byte[f.ArrayLength];
                    for (int i = 0; i < data.Length; i++)
                    {
                        data[i] = kind == SampleKind.Typical ? (byte)(i + 1) : (kind == SampleKind.Maximum ? (byte)0xFF : (byte)0);
                    }
                    input.Data = data;
                    break;
                }

                case FieldKind.String:
                    if (kind == SampleKind.Typical) input.Text = "Hello, protocol studio".Substring(0, Math.Min(f.ArrayLength, 22));
                    else if (kind == SampleKind.Maximum) input.Text = new string('~', f.ArrayLength);
                    else input.Text = string.Empty;
                    break;
            }

            return input;
        }
    }

    /// <summary>Access to the sample definitions that ship with Protocol Studio.</summary>
    public static class Samples
    {
        private const string Prefix = "Sample.";

        public static IList<string> Names
        {
            get
            {
                var names = new List<string>();
                foreach (string resource in typeof(Samples).Assembly.GetManifestResourceNames())
                {
                    if (resource.StartsWith(Prefix, StringComparison.Ordinal))
                    {
                        names.Add(resource.Substring(Prefix.Length));
                    }
                }
                names.Sort(StringComparer.Ordinal);
                return names;
            }
        }

        public static string Load(string name)
        {
            using (System.IO.Stream stream = typeof(Samples).Assembly.GetManifestResourceStream(Prefix + name))
            {
                if (stream == null) throw new InvalidOperationException("Sample '" + name + "' was not found in the assembly.");
                using (var reader = new System.IO.StreamReader(stream, System.Text.Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }
    }
}
