using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Skywatch.Core.Tests.Localization
{
    /// <summary>The text files the mod ships, read as text. No KSP is loaded.</summary>
    internal static class RepoFiles
    {
        public static readonly string Root = FindRoot();

        public static string LocalizationFolder => Path.Combine(Root, "GameData", "Skywatch", "Localization");

        private static string FindRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Skywatch.sln")))
                directory = directory.Parent;
            if (directory == null) throw new InvalidOperationException("Skywatch.sln not found above the test assembly.");
            return directory.FullName;
        }

        public static IEnumerable<string> LanguageFiles() =>
            Directory.Exists(LocalizationFolder)
                ? Directory.GetFiles(LocalizationFolder, "*.cfg").OrderBy(f => f, StringComparer.Ordinal)
                : Enumerable.Empty<string>();

        /// <summary>Every .cs file of the KSP layer, outside the build folders and (unless asked) the Dev tools.</summary>
        public static IEnumerable<string> LayerSources(bool includeDev = false)
        {
            var folder = Path.Combine(Root, "src", "Skywatch");
            return Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
                .Where(f => !Regex.IsMatch(f.Replace('\\', '/'), "/(bin|obj)/"))
                .Where(f => includeDev || !f.Replace('\\', '/').Contains("/Dev/"))
                .OrderBy(f => f, StringComparer.Ordinal);
        }

        public static IEnumerable<string> GameDataConfigs() =>
            Directory.GetFiles(Path.Combine(Root, "GameData", "Skywatch"), "*.cfg").OrderBy(f => f, StringComparer.Ordinal);

        public static string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

        public static string Read(string path) => File.ReadAllText(path, Encoding.UTF8);
    }

    /// <summary>One language file: its code, the comment lines before the node, and its keys in order.</summary>
    internal sealed class LanguageFile
    {
        public string Path;
        public string Code;
        public List<KeyValuePair<string, string>> Entries = new List<KeyValuePair<string, string>>();
        public List<string> Problems = new List<string>();
        public List<string> HeaderComments = new List<string>();

        public IEnumerable<string> Keys => Entries.Select(e => e.Key);

        public string Get(string key) => Entries.First(e => e.Key == key).Value;

        /// <summary>Parses the file as the game does, enough for the checks: Localization { code { key = value } }.</summary>
        public static LanguageFile Parse(string path)
        {
            var file = new LanguageFile { Path = path };
            var depth = 0;
            string pending = null;
            var seenTopLevel = false;
            foreach (var raw in RepoFiles.Read(path).TrimStart('﻿').Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("//", StringComparison.Ordinal))
                {
                    if (!seenTopLevel) file.HeaderComments.Add(line);
                    continue;
                }
                if (line == "{")
                {
                    depth++;
                    if (depth == 2 && pending != null) file.Code = pending;
                    pending = null;
                    continue;
                }
                if (line == "}")
                {
                    depth--;
                    continue;
                }
                var equals = line.IndexOf('=');
                if (equals > 0 && depth == 2)
                {
                    var key = line.Substring(0, equals).Trim();
                    var value = line.Substring(equals + 1).Trim();
                    if (file.Entries.Any(e => e.Key == key)) file.Problems.Add("duplicate key " + key);
                    file.Entries.Add(new KeyValuePair<string, string>(key, value));
                    continue;
                }
                if (depth == 0)
                {
                    seenTopLevel = true;
                    if (line != "Localization") file.Problems.Add("unexpected top-level node '" + line + "'");
                    pending = line;
                    continue;
                }
                if (depth == 1)
                {
                    pending = line;
                    continue;
                }
                file.Problems.Add("cannot read line: " + line);
            }
            if (depth != 0) file.Problems.Add("unbalanced braces");
            return file;
        }

        /// <summary>The value as the game stores it: \uXXXX read as the character.</summary>
        public static string Unescape(string value) =>
            Regex.Replace(value, @"\\u([0-9A-Fa-f]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());

        /// <summary>The parameter numbers a template uses: &lt;&lt;1&gt;&gt;, &lt;&lt;1[a/b/c]&gt;&gt;, &lt;&lt;C:2&gt;&gt;.</summary>
        public static SortedSet<int> Parameters(string value)
        {
            var set = new SortedSet<int>();
            foreach (Match m in Regex.Matches(value, @"<<(?:[A-Za-z]:)?(\d+)"))
                set.Add(int.Parse(m.Groups[1].Value));
            return set;
        }
    }
}
