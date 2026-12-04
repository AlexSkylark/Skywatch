#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Discovery;
using Skywatch.Core.Settings;
using Skywatch.Core.Tests.Localization;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>
    /// Golden test for the whole survey chain (hierarchy, visibility, magnitudes, targets, survey rules, seeded rolls, sectors).
    /// The input is what the game gave Core (Golden/sky-*.txt.gz, recorded by the "capture" group of the in-game suite on the
    /// code before the quality pass); the expected output (Golden/sky-*.expected.txt) is what Core produced from it then.
    /// SKYWATCH_RECORD_GOLDEN=1 writes the expected file again: only when a number is meant to change.
    /// </summary>
    public class GoldenSkyTests
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Folder => Path.Combine(RepoFiles.Root, "tests", "Skywatch.Core.Tests", "Golden");

        [Theory]
        [InlineData("stock")]
        [InlineData("planets")]
        public void ReplayingTheCapturedSkyGivesTheRecordedResults(string install)
        {
            var input = Path.Combine(Folder, "sky-" + install + ".txt.gz");
            var expected = Path.Combine(Folder, "sky-" + install + ".expected.txt");
            Assert.True(File.Exists(input), "missing fixture " + input + ": run the capture group (docs/specs/v0.1-quality-pass.md)");

            var actual = Describe(Read(input));
            if (Environment.GetEnvironmentVariable("SKYWATCH_RECORD_GOLDEN") == "1")
            {
                File.WriteAllText(expected, actual, new UTF8Encoding(false));
                return;
            }
            Assert.True(File.Exists(expected), "missing " + expected);
            Assert.Equal(File.ReadAllText(expected, Encoding.UTF8).Replace("\r\n", "\n"), actual);
        }

        private static string Describe(BalanceSky sky)
        {
            var settings = SkywatchSettings.Defaults;
            var measured = BalanceSimulator.Measure(sky, settings);
            var text = new StringBuilder();
            foreach (var body in measured)
            {
                text.Append(body.Name).Append(" best ").Append(R(body.Best)).Append(" worst ").Append(R(body.Worst))
                    .Append(" within ").Append(string.Join("/", body.WithinReach.Select(R))).Append(" opened ").Append(body.OpenedBy)
                    .Append(" home ").Append(body.InHomeSystem).Append(" sectors ").Append(string.Join(",", body.Sectors)).Append('\n');
            }
            for (var level = 2; level <= settings.LevelCount; level++)
            {
                foreach (var informed in new[] { false, true })
                {
                    var result = BalanceSimulator.Play(sky, measured, level, informed, 40, settings);
                    text.Append("level ").Append(level).Append(informed ? " informed " : " blind ").Append(R(result.MeanSurveys))
                        .Append(" completed ").Append(result.Completed).Append(" steady ").Append(result.SteadyInTime).Append(" found ")
                        .Append(string.Join(",", result.Found.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + "=" + f.Value))).Append('\n');
                }
            }
            return text.ToString();
        }

        private static string R(double value) => value.ToString("R", Inv);

        private static BalanceSky Read(string file)
        {
            string text;
            using (var stream = new GZipStream(File.OpenRead(file), CompressionMode.Decompress))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                text = reader.ReadToEnd();
            var lines = text.Split('\n');
            var sky = new BalanceSky { Bodies = new List<BodyDescriptor>() };
            for (var i = 0; i < lines.Length; i++)
            {
                var f = lines[i].Split('\t');
                switch (f[0])
                {
                    case "home":
                        sky.HomeWorld = f[1];
                        sky.HomeOrbitRadius = double.Parse(f[2], Inv);
                        sky.Days = int.Parse(f[3], Inv);
                        break;
                    case "body":
                        sky.Bodies.Add(new BodyDescriptor(f[1], f[2].Length == 0 ? null : f[2], f[3] == "1", f[4] == "1",
                            double.Parse(f[5], Inv), double.Parse(f[6], Inv), f[7] == "1", f[8] == "1"));
                        break;
                    case "starsector":
                        sky.StarSector = f.Skip(1).Select(v => int.Parse(v, Inv)).ToArray();
                        break;
                    case "samples":
                        var count = int.Parse(f[2], Inv);
                        var samples = new BalanceSample[count];
                        for (var k = 0; k < count; k++)
                        {
                            var s = lines[++i].Split('\t');
                            samples[k] = new BalanceSample
                            {
                                ObserverDistance = double.Parse(s[0], Inv), StarDistance = double.Parse(s[1], Inv),
                                Sector = int.Parse(s[2], Inv), ShowsBest = s[3] == "1", BestInDays = double.Parse(s[4], Inv),
                            };
                        }
                        sky.Samples[f[1]] = samples;
                        break;
                }
            }
            return sky;
        }
    }
}
#endif
