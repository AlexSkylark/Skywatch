#if DEBUG
using Skywatch.Core.Diagnostics;
using Skywatch.Observatory;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// When the top level's reach is automatic, it covers the faintest body of the system that is loaded: catches a reach
    /// left at the default because the system was not read. The faintest body is not named.
    /// </summary>
    internal sealed class TopReachCoversSystemTest : ISelfTest
    {
        public string Id => "top-reach-covers-system";

        public bool CanRun(GameScenes scene) =>
            scene == GameScenes.SPACECENTER &&
            SettingsLoader.Current.Level(SettingsLoader.Current.LevelCount).AutoReach;

        public SelfTestResult Run()
        {
            var settings = SettingsLoader.Current;
            var top = settings.Level(settings.LevelCount);
            var faintest = SettingsLoader.FaintestBody(settings.Theta0Arcseconds);
            if (faintest == null) return SelfTestResult.Fail(Id, "the system's faintest body could not be told");
            return faintest.Magnitude <= top.Reach
                ? SelfTestResult.Pass(Id)
                : SelfTestResult.Fail(Id, $"reach {top.Reach} below the faintest magnitude {faintest.Magnitude:0.00}");
        }
    }
}
#endif
