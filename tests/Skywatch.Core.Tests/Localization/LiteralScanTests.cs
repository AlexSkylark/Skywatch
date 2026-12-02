using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace Skywatch.Core.Tests.Localization
{
    /// <summary>
    /// No player-facing literal in the KSP layer: a string with words is a localization key, sits on a log line, or is
    /// listed in <c>LiteralAllowlist.txt</c> (identifiers: node names, ids, texture names, format strings).
    /// </summary>
    public class LiteralScanTests
    {
        /// <summary>Strict: a literal with words outside the localization files fails the build.</summary>
        private static readonly bool Strict = true;

        private static readonly Regex Literal = new Regex("\\$?@?\"((?:[^\"\\\\]|\\\\.)*)\"");

        private readonly ITestOutputHelper _output;

        public LiteralScanTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static HashSet<string> Allowlist()
        {
            var path = Path.Combine(RepoFiles.Root, "tests", "Skywatch.Core.Tests", "Localization", "LiteralAllowlist.txt");
            return new HashSet<string>(File.ReadAllLines(path).Where(l => l.Trim().Length > 0 && !l.StartsWith("#")));
        }

        /// <summary>True for a literal that reads as words a player could see.</summary>
        internal static bool LooksLikeText(string inner)
        {
            if (!inner.Any(char.IsLetter)) return false;
            if (inner.StartsWith("#LOC_", StringComparison.Ordinal)) return false;
            // Words: a space between two letters, or a sentence/label ending.
            if (Regex.IsMatch(inner, @"\p{L}[ \u00A0]+\p{L}")) return true;
            if (Regex.IsMatch(inner, @"\p{L}[.:!?…]$")) return true;
            return false;
        }

        public static IEnumerable<string> Offenders()
        {
            var allowed = Allowlist();
            foreach (var path in RepoFiles.LayerSources())
            {
                var lines = File.ReadAllLines(path);
                for (var i = 0; i < lines.Length; i++)
                {
                    var trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("///", StringComparison.Ordinal)) continue;
                    if (trimmed.StartsWith("[", StringComparison.Ordinal)) continue;
                    if (Regex.IsMatch(trimmed, @"\bLog\.(Info|Warn|Error|Debug|Exception)\b|Debug\.Log|throw new")) continue;
                    foreach (Match m in Literal.Matches(lines[i]))
                    {
                        var inner = m.Groups[1].Value;
                        if (!LooksLikeText(inner) || allowed.Contains(inner)) continue;
                        yield return $"{RepoFiles.Relative(path)}:{i + 1}: {inner}";
                    }
                }
            }
        }

        [Fact]
        public void NoPlayerFacingLiteralInTheLayer()
        {
            var offenders = Offenders().ToList();
            _output.WriteLine(offenders.Count + " literal(s) with words outside the localization files.");
            foreach (var offender in offenders) _output.WriteLine(offender);
            if (Strict) Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders.Take(40)));
        }
    }
}
