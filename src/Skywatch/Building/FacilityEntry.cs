using System.Collections.Generic;

namespace Skywatch.Building
{
    /// <summary>
    /// The stock building setup looks its facility up by name in the planet system's list, so one entry is added
    /// while it runs and removed right after. It must not stay: a new Career walks that list assuming every entry is
    /// an upgradeable stock facility.
    /// </summary>
    internal static class FacilityEntry
    {
        public static void Add(UnityEngine.Transform root)
        {
            Remove();
            var entry = new PSystemSetup.SpaceCenterFacility
            {
                name = ObservatoryBuilding.FacilityName,
                facilityName = ObservatoryBuilding.FacilityName,
                facilityTransform = root,
                spawnPoints = new PSystemSetup.SpaceCenterFacility.SpawnPoint[0],
            };
            var entries = new List<PSystemSetup.SpaceCenterFacility>(PSystemSetup.Instance.SpaceCenterFacilities) { entry };
            PSystemSetup.Instance.SpaceCenterFacilities = entries.ToArray();
        }

        public static void Remove()
        {
            var setup = PSystemSetup.Instance;
            if (setup == null || setup.SpaceCenterFacilities == null) return;
            var entries = new List<PSystemSetup.SpaceCenterFacility>(setup.SpaceCenterFacilities);
            if (entries.RemoveAll(e => e != null && e.name == ObservatoryBuilding.FacilityName) > 0)
                setup.SpaceCenterFacilities = entries.ToArray();
        }
    }
}
