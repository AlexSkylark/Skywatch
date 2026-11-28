using System;
using Skywatch.Core.Survey;

namespace Skywatch.Observatory
{
    /// <summary>
    /// The Study's science as one stock science subject per body, so it appears in the R&amp;D archive. No vessel or
    /// part: the experiment (GameData/Skywatch/Science.cfg) has no situation mask and is only used here.
    ///
    /// The subject's science and cap are kept before the difficulty multiplier, because the archive applies it when it
    /// shows them; the science added to the pool has it applied once. The game rebuilds subject titles from their ids on
    /// load, so the title is set again in every scene.
    /// </summary>
    internal static class StudySubjects
    {
        public const string ExperimentId = "skywatchStudy";
        private const string Prefix = ExperimentId + "@";

        public static string Id(CelestialBody body) => Prefix + body.name + ExperimentSituations.InSpaceHigh;

        public static bool IsStudySubject(ScienceSubject subject) =>
            subject != null && subject.id != null && subject.id.StartsWith(Prefix, StringComparison.Ordinal);

        private static string Title(CelestialBody body) => "Observatory study of " + body.displayName.LocalizeRemoveGender();

        /// <summary>
        /// Records the study of <paramref name="body"/> and adds what its subject has left of
        /// <paramref name="amount"/> (before the multiplier). Returns the science added.
        /// </summary>
        public static double Pay(CelestialBody body, double amount, double multiplier)
        {
            var research = ResearchAndDevelopment.Instance;
            if (research == null || body == null || !(amount > 0)) return 0;

            var experiment = ResearchAndDevelopment.GetExperiment(ExperimentId);
            if (experiment == null)
            {
                Log.Warn($"Experiment '{ExperimentId}' is missing; the study of {body.bodyName} is not archived.");
                return Add(research, Rewards.Credited(amount, multiplier));
            }

            var subject = ResearchAndDevelopment.GetSubjectByID(Id(body));
            if (subject == null)
            {
                // Only when absent: asking again would overwrite the stored cap with the experiment's.
                subject = ResearchAndDevelopment.GetExperimentSubject(experiment, ExperimentSituations.InSpaceHigh, body, "", "");
                subject.scienceCap = (float)amount;
            }
            subject.title = Title(body);

            var pay = Rewards.Remaining(amount, subject.scienceCap, subject.science);
            if (pay <= 0) return 0;
            subject.science += (float)pay;
            subject.scientificValue = ResearchAndDevelopment.GetSubjectValue(subject.science, subject);
            return Add(research, Rewards.Credited(pay, multiplier));
        }

        public static void RestoreTitles()
        {
            if (ResearchAndDevelopment.Instance == null || FlightGlobals.fetch == null) return;
            foreach (var subject in ResearchAndDevelopment.GetSubjects())
            {
                if (!IsStudySubject(subject)) continue;
                var body = BodyOf(subject);
                if (body != null) subject.title = Title(body);
            }
        }

        /// <summary>The body a study subject is about; null if it no longer exists.</summary>
        public static CelestialBody BodyOf(ScienceSubject subject)
        {
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && Id(body) == subject.id) return body;
            }
            return null;
        }

        private static double Add(ResearchAndDevelopment research, double science)
        {
            if (science > 0) research.AddScience((float)science, TransactionReasons.Progression);
            return science;
        }
    }
}
