using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ProtocolStudio.Core
{
    /// <summary>Tries every message of a protocol against a packet and explains the best match.</summary>
    public static class PacketAnalyzer
    {
        /// <summary>Returns the candidates ordered from best to worst match.</summary>
        public static IList<DecodeResult> Analyze(ProtocolDefinition def, byte[] data)
        {
            var results = new List<DecodeResult>();
            foreach (MessageDefinition m in def.Messages)
            {
                results.Add(PacketCodec.Decode(def, m, data));
            }
            return results.OrderBy(r => r.Score).ToList();
        }

        /// <summary>Formats the analysis of one packet as plain text.</summary>
        public static string Format(ProtocolDefinition def, ParsedPacket packet, int number)
        {
            var sb = new StringBuilder();

            if (packet.Data == null)
            {
                sb.AppendLine("Packet #" + number + " (line " + packet.Line + "): cannot read - " + packet.Error);
                return sb.ToString();
            }

            sb.AppendLine("Packet #" + number + "  -  " + packet.Data.Length + " byte" + (packet.Data.Length == 1 ? string.Empty : "s"));
            sb.AppendLine(HexUtil.Format(packet.Data));
            sb.AppendLine();

            IList<DecodeResult> ranked = Analyze(def, packet.Data);
            if (ranked.Count == 0)
            {
                sb.AppendLine("The definition has no messages to compare against.");
                return sb.ToString();
            }

            DecodeResult best = ranked[0];
            string verdict;
            if (best.IsExactMatch) verdict = "exact match";
            else if (best.MatchesLayout) verdict = "matches the layout, but " + best.Problems.Count + " problem" + (best.Problems.Count == 1 ? string.Empty : "s") + " found";
            else verdict = "closest match, " + best.Problems.Count + " problem" + (best.Problems.Count == 1 ? string.Empty : "s");

            sb.AppendLine("Best match: " + best.Message.Name + "  (" + verdict + ")");

            foreach (DecodedField d in best.Fields)
            {
                string offset = (d.BitOffset / 8) + "." + (d.BitOffset % 8);
                sb.AppendLine("  " + (d.IsProblem ? "! " : "  ")
                    + offset.PadRight(6)
                    + d.Field.BitWidth.ToString().PadLeft(4) + " bit  "
                    + d.Field.Name.PadRight(16)
                    + d.Field.TypeText.PadRight(14)
                    + d.Value);
            }

            if (best.Problems.Count > 0)
            {
                sb.AppendLine();
                foreach (string problem in best.Problems)
                {
                    sb.AppendLine("  - " + problem);
                }
            }

            if (ranked.Count > 1)
            {
                sb.AppendLine();
                sb.Append("Other messages checked: ");
                var others = new List<string>();
                for (int i = 1; i < ranked.Count; i++)
                {
                    others.Add(ranked[i].Message.Name + " (" + (ranked[i].LengthOk ? string.Empty : "wrong size, ") + ranked[i].ConstMismatches + " constant mismatch" + (ranked[i].ConstMismatches == 1 ? string.Empty : "es") + ")");
                }
                sb.AppendLine(string.Join(", ", others));
            }

            return sb.ToString();
        }
    }
}
