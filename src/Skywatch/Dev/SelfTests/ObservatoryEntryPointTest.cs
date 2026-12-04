#if DEBUG
using Skywatch.Building;
using Skywatch.Core.Diagnostics;
using Skywatch.Observatory.Window;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// The Space Center has the entry points Core's rule asks for: the building alone when it works, the toolbar
    /// button when it does not, both with <c>toolbarButton = always</c>.
    /// </summary>
    internal sealed class ObservatoryEntryPointTest : ISelfTest
    {
        public string Id => "observatory-entry-point";

        public bool CanRun(GameScenes scene) =>
            scene == GameScenes.SPACECENTER && ObservatoryWindow.Instance != null &&
            BuildingStatus.Availability != BuildingAvailability.Pending;

        public SelfTestResult Run()
        {
            var available = BuildingStatus.Availability == BuildingAvailability.Available;
            var controller = BuildingController.Instance;
            var clickable = controller != null && controller.Building != null && controller.Building.Ready &&
                            controller.Model != null;
            if (available && !clickable) return SelfTestResult.Fail(Id, "reported available but has no ready building");
            if (!available && clickable) return SelfTestResult.Fail(Id, "a building exists but is reported unavailable");

            var window = ObservatoryWindow.Instance;
            var wanted = window.WantsButton();
            if (wanted != (window.Button != null))
                return SelfTestResult.Fail(Id, wanted ? "the toolbar button is missing" : "an unwanted toolbar button");
            return SelfTestResult.Pass(Id);
        }
    }
}
#endif
