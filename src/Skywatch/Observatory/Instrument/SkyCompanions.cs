using System;
using System.Collections.Generic;
using Skywatch.Core.Observation;
using Skywatch.Core.Sectors;
using Skywatch.Visibility;
using Skywatch.Config;

namespace Skywatch.Observatory.Instrument
{
    /// <summary>Hands Core's faint-companions rule the magnitudes it asks for, now and at the parent's next best.</summary>
    internal static class SkyCompanions
    {
        public static CompanionRequest Request(Sky sky, SkywatchScenario scenario, double ut, double reach)
        {
            var outlooks = new Dictionary<string, ApproachOutlook?>(StringComparer.Ordinal);
            return new CompanionRequest
            {
                Ledger = scenario.Ledger,
                Hierarchy = scenario.Hierarchy,
                System = sky.System,
                HomeWorld = sky.Home != null ? sky.Home.bodyName : null,
                BodiesWithVessels = new HashSet<string>(VesselBodies.Current()),
                Reach = reach,
                Window = SettingsLoader.Current.FaintSignalWindow,
                MagnitudeNow = (parent, child) => sky.Magnitude(child, ut),
                MagnitudeAtBest = (parent, child) =>
                {
                    // The home planet's moons do not change distance with any alignment: "now" only.
                    if (sky.HomePlanet != null && parent == sky.HomePlanet.bodyName) return null;
                    if (!outlooks.TryGetValue(parent, out var outlook))
                    {
                        outlook = sky.Outlook(parent, ut);
                        outlooks[parent] = outlook;
                    }
                    return outlook.HasValue ? sky.Magnitude(child, ut + outlook.Value.Delay) : null;
                },
            };
        }
    }
}
