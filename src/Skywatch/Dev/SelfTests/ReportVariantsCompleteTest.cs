#if DEBUG
using System;
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Survey;
using Skywatch.Observatory.Text;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Every sentence set the report can choose from has as many sentences as ReportRules expects, and every orbit
    /// sentence names what is orbited. A gap would otherwise show only when a report happened to pick it.
    /// </summary>
    internal sealed class ReportVariantsCompleteTest : ISelfTest
    {
        public string Id => "report-variants-complete";

        public bool CanRun(GameScenes scene) => scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION;

        public SelfTestResult Run()
        {
            var offenders = new List<string>();
            foreach (VariantSet set in Enum.GetValues(typeof(VariantSet)))
            {
                var sentences = ReportText.SentencesOf(set);
                Check(set.ToString(), sentences, offenders);
                var moon = set == VariantSet.OrbitMoon || set == VariantSet.StudyMoon;
                if (!moon && set != VariantSet.OrbitPlanet && set != VariantSet.StudyPlanet && set != VariantSet.BinaryKnown) continue;
                const string placeholder = "<<1>>";
                for (var i = 0; i < sentences.Length; i++)
                {
                    if (sentences[i] != null && !sentences[i].Contains(placeholder))
                        offenders.Add($"{set}[{i}] lacks {placeholder}");
                }
            }
            Check("first discovery closing", ReportText.ClosingsOf(ReportOutcome.FirstDiscovery), offenders);
            Check("discovery closing", ReportText.ClosingsOf(ReportOutcome.Discovery), offenders);
            Check("nothing new closing", ReportText.ClosingsOf(ReportOutcome.NothingNew), offenders);
            Check("observe closing", ReportText.ClosingsOfKind(ActivityKinds.Observe), offenders);
            Check("study closing", ReportText.ClosingsOfKind(ActivityKinds.Study), offenders);
            return SelfTestResult.FailIfAny(Id, "incomplete report text", offenders);
        }

        private static void Check(string name, string[] sentences, List<string> offenders)
        {
            if (sentences.Length != ReportRules.VariantCount)
                offenders.Add($"{name} has {sentences.Length} sentences, expected {ReportRules.VariantCount}");
            for (var i = 0; i < sentences.Length; i++)
            {
                if (string.IsNullOrEmpty(sentences[i])) offenders.Add($"{name}[{i}] is empty");
            }
        }
    }
}
#endif
