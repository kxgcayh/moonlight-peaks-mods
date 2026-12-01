using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MoonlightPeaks.BahasaIndonesia
{
    /// <summary>
    /// Checks a pack line against the game's current English text, so a game update that rewrites a line or
    /// changes its placeholders falls back to English instead of showing a stale or broken translation.
    /// The token pattern and hash must match the ones the translation tooling used to write _source-hashes.json.
    /// </summary>
    internal static class TextGuard
    {
        internal enum Verdict { Ok, SourceChanged, TokensDiffer }

        private static readonly Regex TokenRe =
            new Regex(@"\{[^{}]*\}|<[^<>]*>|\[[A-Za-z0-9_:./#-]+\]|%[sd]|\\n", RegexOptions.Compiled);

        public static Verdict Check(string english, PackLoader.Entry entry)
        {
            if (entry.SourceHash != null && !string.Equals(entry.SourceHash, Hash(english), StringComparison.Ordinal))
                return Verdict.SourceChanged;
            if (!SameTokens(english, entry.Text) || Count(english, '\n') != Count(entry.Text, '\n'))
                return Verdict.TokensDiffer;
            return Verdict.Ok;
        }

        /// <summary>First 12 hex chars of SHA-1 over the UTF-8 English text.</summary>
        public static string Hash(string text)
        {
            using var sha = SHA1.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            var sb = new StringBuilder(12);
            for (int i = 0; i < 6; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        private static bool SameTokens(string a, string b)
        {
            var ta = Tokens(a);
            var tb = Tokens(b);
            return ta.Count == tb.Count && ta.All(kv => tb.TryGetValue(kv.Key, out var n) && n == kv.Value);
        }

        private static Dictionary<string, int> Tokens(string s)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match m in TokenRe.Matches(s))
                d[m.Value] = d.TryGetValue(m.Value, out var n) ? n + 1 : 1;
            return d;
        }

        private static int Count(string s, char c)
        {
            int n = 0;
            foreach (var ch in s) if (ch == c) n++;
            return n;
        }
    }
}
