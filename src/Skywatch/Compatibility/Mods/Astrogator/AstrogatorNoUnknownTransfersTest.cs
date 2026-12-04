#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Skywatch.Dev.SelfTests;

namespace Skywatch.Compatibility.Mods.Astrogator
{
    /// <summary>
    /// A transfer list Astrogator builds (here from the home world, on the main thread, so the patch runs; Astrogator's
    /// own list is left alone) has no destination Skywatch hides from other mods. Skipped unless the integration is on.
    /// </summary>
    internal sealed class AstrogatorNoUnknownTransfersTest : ISelfTest
    {
        public string Id => "astrogator-no-unknown-transfers";

        public bool CanRun(GameScenes scene) =>
            scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION || scene == GameScenes.FLIGHT;

        public SelfTestResult Run()
        {
            var integration = CompatRegistry.Find("Astrogator");
            if (integration == null || !integration.IsApplied || FlightGlobals.fetch == null) return null;
            var home = FlightGlobals.GetHomeBody();
            if (home == null) return null;

            var destinations = AstrogatorTransfers.BuildTransfers(home);
            if (destinations == null) return null;
            var offenders = new List<string>();
            foreach (var destination in destinations)
            {
                if (UnknownBodies.IsUnknown(destination)) offenders.Add(((CelestialBody)destination).bodyName);
            }
            return SelfTestResult.FailIfAny(Id, "transfers to bodies hidden from other mods", offenders);
        }
    }
}
#endif
