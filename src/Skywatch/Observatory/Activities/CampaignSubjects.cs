using System;
using Skywatch.Core.Options;
using Skywatch.Core.Settings;
using Skywatch.Core.Activities;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Activities
{
    /// <summary>
    /// A body's observing campaign: one stock science subject holding all its discovery science (survey, observation and
    /// study), so it appears in the R&amp;D archive and fills as the body advances. No vessel or part: the experiment
    /// (GameData/Skywatch/Science.cfg) has no situation mask and is only used here.
    ///
    /// The subject's science and cap are kept before the difficulty multiplier, because the archive applies it when it
    /// shows them; the science added to the pool has it applied once. The game rebuilds subject titles from their ids on
    /// load, so the title is set again in every scene.
    ///
    /// The subject fills when the science is earned, also when <see cref="ScienceAwards"/> has it paid out later.
    /// </summary>
    internal static class CampaignSubjects
    {
        public const string ExperimentId = "skywatchCampaign";
        private const string Prefix = ExperimentId + "@";

        public static string Id(CelestialBody body) => Prefix + body.name + ExperimentSituations.InSpaceHigh;

        public static bool IsCampaignSubject(ScienceSubject subject) =>
            subject != null && subject.id != null && subject.id.StartsWith(Prefix, StringComparison.Ordinal);

        private static string Title(CelestialBody body) => ObservatoryText.CampaignTitle(body.displayName.LocalizeRemoveGender());

        /// <summary>
        /// Adds a stage's <paramref name="share"/> to the campaign of <paramref name="body"/>, registering it on the first
        /// payment with <paramref name="cap"/>: at most what is left (both before the multiplier). Returns the science
        /// earned.
        /// </summary>
        public static double Pay(CelestialBody body, double share, double cap, double multiplier)
        {
            var research = ResearchAndDevelopment.Instance;
            if (research == null || body == null || !(share > 0) || !(cap > 0)) return 0;

            var experiment = ResearchAndDevelopment.GetExperiment(ExperimentId);
            if (experiment == null)
            {
                Log.Warn($"Experiment '{ExperimentId}' is missing; science for {body.bodyName} is not archived.");
                return Add(research, body, Rewards.Credited(share, multiplier));
            }

            var subject = ResearchAndDevelopment.GetSubjectByID(Id(body));
            if (subject == null)
            {
                // Only when absent: asking again would overwrite the stored cap with the experiment's.
                subject = ResearchAndDevelopment.GetExperimentSubject(experiment, ExperimentSituations.InSpaceHigh, body, "", "");
                subject.scienceCap = (float)cap;
            }
            subject.title = Title(body);
            // The cap follows the rewards option, which can change between payments.
            if (subject.scienceCap != (float)cap) subject.scienceCap = (float)cap;

            var pay = Rewards.Remaining(share, subject.scienceCap, subject.science);
            if (pay <= 0) return 0;
            subject.science += (float)pay;
            subject.scientificValue = ResearchAndDevelopment.GetSubjectValue(subject.science, subject);
            return Add(research, body, Rewards.Credited(pay, multiplier));
        }

        public static void RestoreTitles()
        {
            if (ResearchAndDevelopment.Instance == null || FlightGlobals.fetch == null) return;
            foreach (var subject in ResearchAndDevelopment.GetSubjects())
            {
                if (!IsCampaignSubject(subject)) continue;
                var body = BodyOf(subject);
                if (body != null) subject.title = Title(body);
            }
        }

        /// <summary>
        /// Writes the current cap into every campaign subject (the rewards option may have changed). Science already paid
        /// is never taken back: a subject above its new cap simply pays nothing more.
        /// </summary>
        public static int RefreshCaps(SkywatchSettings settings, GameOptions options)
        {
            if (ResearchAndDevelopment.Instance == null || FlightGlobals.fetch == null) return 0;
            var changed = 0;
            foreach (var subject in ResearchAndDevelopment.GetSubjects())
            {
                if (!IsCampaignSubject(subject)) continue;
                var body = BodyOf(subject);
                if (body == null) continue;
                var raw = body.scienceValues != null ? body.scienceValues.InSpaceHighDataValue : (double?)null;
                var cap = (float)Rewards.CampaignCap(raw, settings, options);
                if (!(cap > 0) || subject.scienceCap == cap) continue;
                subject.scienceCap = cap;
                subject.scientificValue = ResearchAndDevelopment.GetSubjectValue(subject.science, subject);
                changed++;
            }
            return changed;
        }

        /// <summary>The body a campaign subject is about; null if it no longer exists.</summary>
        public static CelestialBody BodyOf(ScienceSubject subject)
        {
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body != null && Id(body) == subject.id) return body;
            }
            return null;
        }

        /// <summary>
        /// The subject a research queue lists science under: the campaign's own, or a stand-in with its id and title when
        /// the science is not archived. Never null.
        /// </summary>
        public static ScienceSubject ForQueue(string id)
        {
            var subject = ResearchAndDevelopment.GetSubjectByID(id);
            if (subject != null) return subject;
            subject = new ScienceSubject(id, id, 1f, 1f, 1f);
            var body = BodyOf(subject);
            if (body != null) subject.title = Title(body);
            return subject;
        }

        private static double Add(ResearchAndDevelopment research, CelestialBody body, double science)
        {
            ScienceAwards.Pay(research, Id(body), science);
            return science;
        }
    }
}
