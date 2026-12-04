#if DEBUG
using Skywatch.Core.Diagnostics;
using Skywatch.Dev.SelfTests;
using Skywatch.Observatory.Activities;

namespace Skywatch.Compatibility.Mods.Bureaucracy
{
    /// <summary>
    /// With Bureaucracy handling upgrades in a Career game: exactly one "Skywatch Observatory" facility, and an open
    /// project asks for the Observatory's level plus one. Skipped in every other case.
    /// </summary>
    internal sealed class BureaucracyObservatoryFacilityTest : ISelfTest
    {
        public string Id => "bureaucracy-observatory-facility";

        public bool CanRun(GameScenes scene) => scene == GameScenes.SPACECENTER;

        public SelfTestResult Run()
        {
            var integration = CompatRegistry.Find("Bureaucracy");
            var construction = Observatory.Activities.LevelUpgrade.Construction;
            var scenario = SkywatchScenario.Instance;
            if (integration == null || !integration.IsApplied || construction == null || scenario == null ||
                scenario.Observatory == null || !construction.Handles)
                return null;

            var count = BureaucracyConstruction.FacilityCount();
            if (count != 1) return SelfTestResult.Fail(Id, $"{count} Observatory facilities in Bureaucracy, expected 1");
            double remaining;
            var project = construction.Project(out remaining);
            if (project != null && project.Level != scenario.Observatory.Level + 1)
                return SelfTestResult.Fail(Id, $"the project builds level {project.Level}, the Observatory is at {scenario.Observatory.Level}");
            return SelfTestResult.Pass(Id);
        }
    }
}
#endif
