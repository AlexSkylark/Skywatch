#if DEBUG
using Skywatch.Building;
using Skywatch.Core.Diagnostics;
using Skywatch.Core.Levels;
using Skywatch.Observatory;
using Skywatch.PerSave;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>The building shows the model of Skywatch's level (the highest where there is no discovery).</summary>
    internal sealed class ObservatoryBuildingLevelTest : ISelfTest
    {
        public string Id => "observatory-building-level";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.FLIGHT) &&
            SkywatchScenario.Instance != null && BuildingController.Instance != null &&
            BuildingController.Instance.Root != null && BuildingController.Instance.Root.activeInHierarchy;

        public SelfTestResult Run()
        {
            var scenario = SkywatchScenario.Instance;
            var controller = BuildingController.Instance;
            var expected = LevelPurchase.DisplayLevel(scenario.Mode, scenario.Observatory.Level, SettingsLoader.Current,
                OptionsReader.Current());
            if (controller.Model == null) return SelfTestResult.Fail(Id, "no model");
            return controller.ModelLevel == expected
                ? SelfTestResult.Pass(Id)
                : SelfTestResult.Fail(Id, $"model of level {controller.ModelLevel}, expected {expected}");
        }
    }
}
#endif
