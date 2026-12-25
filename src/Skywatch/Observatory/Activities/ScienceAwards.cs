using System;
using Skywatch.Core.Activities;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Activities
{
    /// <summary>
    /// Hands discovery science to the game: straight to its science, or to the research queue of a mod that pays all
    /// science out over time. Core decides which; science the queue cannot take now is held in the save.
    /// </summary>
    internal static class ScienceAwards
    {
        /// <summary>
        /// The research queue of the integration that provides one, or null. Written by that integration only while it is
        /// active.
        /// </summary>
        public static IResearchQueue Queue { get; set; }

        // The queue refused an amount in this scene: nothing more is offered to it until the next one.
        private static SkywatchScenario _refusedIn;

        /// <summary>Pays an amount earned on a body's campaign, the difficulty multiplier already applied.</summary>
        public static void Pay(ResearchAndDevelopment research, string subjectId, double science)
        {
            if (!(science > 0)) return;
            var scenario = SkywatchScenario.Instance;
            var route = scenario == null ? ScienceRoute.Direct : RouteOfAward(scenario);
            if (route == ScienceRoute.Direct)
            {
                research.AddScience((float)science, TransactionReasons.Progression);
                return;
            }
            if (route == ScienceRoute.Queue && TryQueue(scenario, subjectId, science))
            {
                Post(ObservatoryText.ScienceQueued(science));
                return;
            }
            scenario.Observatory.HeldScience.Add(subjectId, science);
            Log.Info($"{science} science of {subjectId} held until the research queue runs.");
            Post(ObservatoryText.ScienceHeld(science));
        }

        /// <summary>Hands over what is held, as soon as it can be. Called every frame: it only counts while nothing is held.</summary>
        public static void ReleaseHeld(SkywatchScenario scenario)
        {
            var held = scenario.Observatory.HeldScience;
            if (held.Count == 0) return;
            try
            {
                var research = ResearchAndDevelopment.Instance;
                if (research == null) return;
                var route = ScienceRouting.ForHeld(Queue != null && Queue.Exists, IsReady(scenario));
                if (route == ScienceRoute.Hold) return;

                double queued = 0;
                while (held.Count > 0)
                {
                    var award = held.First;
                    if (route == ScienceRoute.Queue)
                    {
                        if (!TryQueue(scenario, award.SubjectId, award.Science)) break;
                        held.RemoveFirst();
                        queued += award.Science;
                    }
                    else
                    {
                        held.RemoveFirst();
                        research.AddScience((float)award.Science, TransactionReasons.Progression);
                        Log.Info($"{award.Science} held science of {award.SubjectId} added: this game has no research queue any more.");
                    }
                }
                if (queued > 0) Post(ObservatoryText.ScienceQueued(queued));
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(ScienceAwards) + "." + nameof(ReleaseHeld), e);
            }
        }

        private static ScienceRoute RouteOfAward(SkywatchScenario scenario)
        {
            if (Queue == null) return ScienceRoute.Direct;
            try
            {
                return ScienceRouting.ForAward(Queue.TakesScience, IsReady(scenario));
            }
            catch (Exception e)
            {
                // Held, not added: a held amount can still go to the queue later.
                Patches.PatchRegistry.ReportError(nameof(ScienceAwards) + "." + nameof(Pay), e);
                return ScienceRoute.Hold;
            }
        }

        private static bool IsReady(SkywatchScenario scenario) =>
            Queue != null && !ReferenceEquals(_refusedIn, scenario) && Queue.Ready;

        private static bool TryQueue(SkywatchScenario scenario, string subjectId, double science)
        {
            try
            {
                Queue.Add(CampaignSubjects.ForQueue(subjectId), science);
                Log.Info($"{science} science of {subjectId} added to the research queue.");
                return true;
            }
            catch (Exception e)
            {
                _refusedIn = scenario;
                Log.Exception(e, "research queue (tried again in the next scene)");
                return false;
            }
        }

        private static void Post(string message) =>
            ScreenMessages.PostScreenMessage(message, 5f, ScreenMessageStyle.UPPER_CENTER);
    }
}
