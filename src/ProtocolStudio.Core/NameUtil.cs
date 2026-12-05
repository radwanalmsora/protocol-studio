using System;
using System.Collections.Generic;
using System.Text;

namespace ProtocolStudio.Core
{
    /// <summary>Helpers for turning definition names into valid C# identifiers.</summary>
    public static class NameUtil
    {
        private static readonly HashSet<string> Keywords = new HashSet<string>(new[]
        {
            "abstract","as","base","bool","break","byte","case","catch","char","checked","class","const","continue",
            "decimal","default","delegate","do","double","else","enum","event","explicit","extern","false","finally",
            "fixed","float","for","foreach","goto","if","implicit","in","int","interface","internal","is","lock","long",
            "namespace","new","null","object","operator","out","override","params","private","protected","public",
            "readonly","ref","return","sbyte","sealed","short","sizeof","stackalloc","static","string","struct","switch",
            "this","throw","true","try","typeof","uint","ulong","unchecked","unsafe","ushort","using","virtual","void",
            "volatile","while"
        });

        /// <summary>Converts snake_case or camelCase names to PascalCase.</summary>
        public static string ToPascal(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Field";
            string[] parts = name.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            foreach (string part in parts)
            {
                sb.Append(char.ToUpperInvariant(part[0]));
                if (part.Length > 1) sb.Append(part, 1, part.Length - 1);
            }
            if (sb.Length == 0) return "Field";
            if (sb[0] >= '0' && sb[0] <= '9') sb.Insert(0, '_');
            return sb.ToString();
        }

        public static bool IsValidIdentifier(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (!IsAsciiLetterOrUnderscore(name[0])) return false;
            for (int i = 1; i < name.Length; i++)
            {
                if (!IsAsciiLetterOrUnderscore(name[i]) && !(name[i] >= '0' && name[i] <= '9')) return false;
            }
            return !Keywords.Contains(name);
        }

        public static bool IsValidNamespace(string ns)
        {
            if (string.IsNullOrWhiteSpace(ns)) return false;
            foreach (string part in ns.Split('.'))
            {
                if (!IsValidIdentifier(part)) return false;
            }
            return true;
        }

        internal static bool IsAsciiLetterOrUnderscore(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';
        }
    }
}
