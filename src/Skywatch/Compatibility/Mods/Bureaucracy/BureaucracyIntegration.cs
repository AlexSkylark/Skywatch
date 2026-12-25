using System;
using System.Collections.Generic;
using Skywatch.Observatory.Activities;

namespace Skywatch.Compatibility.Mods.Bureaucracy
{
    /// <summary>
    /// Bureaucracy turns every KSC upgrade into a construction project paid by its monthly budget. This integration
    /// makes the Observatory one more facility of that system (see <see cref="BureaucracyConstruction"/>), so its
    /// levels are built, prioritised and cancelled like the stock buildings'. It also pays science out of that budget,
    /// through a research queue; discovery science joins it (see <see cref="BureaucracyResearch"/>). The two are
    /// independent: one still works if the other's members are missing.
    /// </summary>
    internal sealed class BureaucracyIntegration : Integration
    {
        private const string Namespace = "Bureaucracy.";
        private const string ConstructionPart = "construction";
        private const string ResearchPart = "research";

        private BureaucracyResearch _research;

        public override string ModName => "Bureaucracy";

        protected override string[] AssemblyNames => new[] { "Bureaucracy" };

        protected override void Resolve()
        {
            Part(ConstructionPart, () =>
            {
                var manager = Reflect.Type(Namespace + "FacilityManager");
                var facility = Reflect.Type(Namespace + "BureaucracyFacility");
                var upgrade = Reflect.Type(Namespace + "FacilityUpgradeEvent");
                var settings = Reflect.Type(Namespace + "SettingsClass");
                var menu = Reflect.Type(Namespace + "FacilityMenuOverride");

                var members = new BureaucracyMembers
                {
                    ManagerType = manager,
                    ManagerInstance = Reflect.Field(manager, "Instance"),
                    Facilities = Reflect.Field(manager, "Facilities"),
                    GetFacilityByName = Reflect.Method(manager, "GetFacilityByName", new[] { typeof(string) }),
                    SetPriority = Reflect.Method(manager, "SetPriority", new[] { facility, typeof(bool) }),
                    DrawWarningDialog = Reflect.Method(manager, "DrawWarningDialog", new[] { facility }),
                    FacilityConstructor = Reflect.Constructor(facility, typeof(string)),
                    FacilityUpgrade = Reflect.Field(facility, "Upgrade"),
                    FacilityIsPriority = Reflect.Field(facility, "IsPriority"),
                    FacilityUpgrading = Reflect.Property(facility, "Upgrading"),
                    EventConstructor = Reflect.Constructor(upgrade, typeof(string), facility),
                    EventFacilityId = Reflect.Field(upgrade, "facilityId"),
                    EventRemaining = Reflect.Field(upgrade, "remainingInvestment"),
                    EventOriginalCost = Reflect.Field(upgrade, "originalCost"),
                    EventLevelRequested = Reflect.Field(upgrade, "levelRequested"),
                    EventProgress = Reflect.Method(upgrade, "ProgressUpgrade", new[] { typeof(double) }),
                    SettingsInstance = Reflect.Field(settings, "Instance"),
                    HandleKscUpgrades = Reflect.Field(settings, "HandleKscUpgrades"),
                    MenuTarget = Reflect.Field(menu, "menuToOverride"),
                };
                // The setter is private: it must exist for a project to be opened.
                if (members.FacilityUpgrading.GetSetMethod(true) == null)
                    throw new CompatMissingException("BureaucracyFacility.Upgrading setter");
                BureaucracyConstruction.Bind(members);

                var getById = Reflect.Method(upgrade, "GetFacilityById", new[] { typeof(string) });
                var completed = Reflect.Method(upgrade, "OnEventCompleted", Type.EmptyTypes);
                var handleUpgrade = Reflect.Method(menu, "HandleUpgrade", Type.EmptyTypes);
                var constructor = manager.GetConstructor(Reflect.All, null, Type.EmptyTypes, null);
                if (constructor == null) throw new CompatMissingException("FacilityManager..ctor()");

                return new List<PatchSpec>
                {
                    new PatchSpec(constructor, postfix: Reflect.Own(typeof(BureaucracyConstruction), "AddFacility")),
                    new PatchSpec(getById, prefix: Reflect.Own(typeof(BureaucracyConstruction), "NoStockFacility")),
                    new PatchSpec(members.EventProgress, prefix: Reflect.Own(typeof(BureaucracyConstruction), "KeepProjectOpen")),
                    new PatchSpec(completed, prefix: Reflect.Own(typeof(BureaucracyConstruction), "Completed")),
                    new PatchSpec(handleUpgrade, prefix: Reflect.Own(typeof(BureaucracyConstruction), "HandleUpgrade")),
                };
            });
            Part(ResearchPart, () =>
            {
                _research = new BureaucracyResearch(Namespace);
                return new List<PatchSpec>();
            });
        }

        protected override void OnApplied()
        {
            if (PartsOn.Contains(ConstructionPart)) LevelUpgrade.Construction = new BureaucracyConstruction();
            else OnInactive(); // for the levels it is as if nothing were applied
            if (PartsOn.Contains(ResearchPart)) ScienceAwards.Queue = _research;
        }

#if DEBUG
        public override void DrawDevTools()
        {
            if (UnityEngine.GUILayout.Button("Finish construction now") && !BureaucracyConstruction.FinishNow())
                Log.Info("[DEV] Finish construction now: no project is open.");
        }
#endif

        // Bureaucracy takes over the stock menu's Upgrade button and cannot be reached: the menu hides it and the
        // window sells directly (never a dead button).
        protected override void OnInactive() => LevelUpgrade.MenuUpgradeUnreachable = true;
    }
}
