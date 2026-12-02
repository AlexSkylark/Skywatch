using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Skywatch.Core.Tests.Localization
{
    /// <summary>
    /// The localization files the mod ships (v0.1 translation item): they parse, every key used exists, translations are
    /// complete and use only characters the window's fonts have. They read repository files as text.
    /// </summary>
    public class LocalizationFilesTests
    {
        private static readonly Regex KeyPattern = new Regex(@"#LOC_Skywatch_[A-Za-z0-9_]+");

        private static LanguageFile English() =>
            LanguageFile.Parse(System.IO.Path.Combine(RepoFiles.LocalizationFolder, "en-us.cfg"));

        private static IEnumerable<LanguageFile> Translations() =>
            RepoFiles.LanguageFiles()
                .Where(f => !f.EndsWith("en-us.cfg", StringComparison.Ordinal))
                .Select(LanguageFile.Parse);

        /// <summary>Printable ASCII, Latin-1, Latin Extended-A minus what Michroma and Nunito lack, and typographic marks.</summary>
        internal static bool Allowed(char c)
        {
            if (c >= 0x20 && c <= 0x7E) return true;
            if (c >= 0x00A0 && c <= 0x017F) return "ŢţĳĲſ".IndexOf(c) < 0;
            return "·−–—…’“”€".IndexOf(c) >= 0;
        }

        [Fact]
        public void EveryLanguageFileParsesWithItsOwnCode()
        {
            var files = RepoFiles.LanguageFiles().ToList();
            Assert.Contains(files, f => f.EndsWith("en-us.cfg", StringComparison.Ordinal));
            foreach (var path in files)
            {
                var file = LanguageFile.Parse(path);
                var expected = System.IO.Path.GetFileNameWithoutExtension(path);
                Assert.True(file.Problems.Count == 0, RepoFiles.Relative(path) + ": " + string.Join("; ", file.Problems));
                Assert.True(file.Code == expected, RepoFiles.Relative(path) + ": node is '" + file.Code + "', expected '" + expected + "'");
                Assert.NotEmpty(file.Entries);
            }
        }

        [Fact]
        public void EveryKeyUsedExistsInEnglishAndEveryEnglishKeyIsUsed()
        {
            var english = new HashSet<string>(English().Keys);
            var used = new Dictionary<string, string>();
            foreach (var path in RepoFiles.LayerSources(includeDev: true).Concat(RepoFiles.GameDataConfigs()))
            {
                foreach (Match m in KeyPattern.Matches(RepoFiles.Read(path)))
                    if (!used.ContainsKey(m.Value)) used[m.Value] = RepoFiles.Relative(path);
            }
            var missing = used.Where(u => !english.Contains(u.Key)).Select(u => u.Key + " (" + u.Value + ")").ToList();
            Assert.True(missing.Count == 0, "keys used but not in en-us.cfg: " + string.Join(", ", missing));
            var orphans = english.Where(k => !used.ContainsKey(k)).ToList();
            Assert.True(orphans.Count == 0, "keys in en-us.cfg that no code uses: " + string.Join(", ", orphans));
        }

        [Fact]
        public void KeysAreNamedByAreaWithAsciiOnly()
        {
            foreach (var key in English().Keys)
                Assert.True(Regex.IsMatch(key, @"^#LOC_Skywatch_(Window|Details|Sky|Level|Report|Message|Alarm|Profile|Archive|Dialog|Format|Options)_[A-Za-z0-9_]+$"),
                    "bad key name: " + key);
        }

        [Fact]
        public void ValuesNeverHoldWhatTheGameCannotLoad()
        {
            foreach (var file in RepoFiles.LanguageFiles().Select(LanguageFile.Parse))
            {
                foreach (var entry in file.Entries)
                {
                    var where = file.Code + " " + entry.Key;
                    Assert.False(entry.Value.Contains("//"), where + ": a value cannot hold //");
                    Assert.False(entry.Value.Contains("{") || entry.Value.Contains("}"), where + ": a value cannot hold braces");
                    Assert.False(entry.Value.Contains("#LOC_"), where + ": a value cannot hold a key");
                    Assert.False(entry.Value.Length == 0, where + ": empty value");
                }
            }
        }

        [Fact]
        public void EveryCharacterIsInTheWindowFonts()
        {
            foreach (var file in RepoFiles.LanguageFiles().Select(LanguageFile.Parse))
            {
                foreach (var entry in file.Entries)
                {
                    foreach (var c in LanguageFile.Unescape(entry.Value))
                    {
                        if (c == '\n' || c == '\t') continue;
                        Assert.True(Allowed(c), $"{file.Code} {entry.Key}: character U+{(int)c:X4} '{c}' is not in the window's fonts");
                    }
                }
            }
        }

        [Fact]
        public void TranslationsHaveTheKeysAndParametersOfEnglishAndTheNotice()
        {
            var english = English();
            foreach (var file in Translations())
            {
                var different = english.Keys.Except(file.Keys).Concat(file.Keys.Except(english.Keys)).Take(10).ToList();
                Assert.True(file.Keys.SequenceEqual(english.Keys), file.Code + ": keys differ from en-us.cfg (missing, extra or in another order): " + string.Join(", ", different));
                foreach (var entry in file.Entries)
                {
                    var expected = LanguageFile.Parameters(english.Get(entry.Key));
                    var actual = LanguageFile.Parameters(entry.Value);
                    Assert.True(expected.SetEquals(actual), $"{file.Code} {entry.Key}: parameters [{string.Join(",", actual)}] instead of [{string.Join(",", expected)}]");
                }
                Assert.True(file.HeaderComments.Count >= 2 && file.HeaderComments[0].Contains("made with AI")
                    && file.HeaderComments.Any(l => l.Contains("native speaker")), file.Code + ": the AI notice is missing at the top");
            }
        }

        [Fact]
        public void AnAmountOfFundsIsSaidWithTheIconAndNoWord()
        {
            // The window draws the game's funds icon before the amount (the amount is passed with it), so the
            // template holds only the two parameters.
            foreach (var file in RepoFiles.LanguageFiles().Select(LanguageFile.Parse))
            {
                var value = file.Get("#LOC_Skywatch_Format_FundsThen");
                Assert.True(value == "<<1>>, <<2>>", file.Code + ": FundsThen is '" + value + "'");
                Assert.False(file.Keys.Contains("#LOC_Skywatch_Level_PriceFunds"), file.Code + ": PriceFunds is not used");
            }
        }

        [Fact]
        public void PluralBracketsHaveThreeForms()
        {
            foreach (var file in RepoFiles.LanguageFiles().Select(LanguageFile.Parse))
            {
                foreach (var entry in file.Entries)
                {
                    foreach (Match m in Regex.Matches(entry.Value, @"<<\d+\[([^\]]*)\]>>"))
                        Assert.True(m.Groups[1].Value.Split('/').Length == 3, $"{file.Code} {entry.Key}: '{m.Value}' must have three forms (zero/one/other)");
                }
            }
        }
    }
}
