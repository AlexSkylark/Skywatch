using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using KSP.UI.Screens;
using Skywatch.Building;
using Skywatch.Core.Levels;
using Skywatch.Observatory;
using Upgradeables;

namespace Skywatch.Compatibility.Mods.Bureaucracy
{
    /// <summary>The members of Bureaucracy this integration uses, all found before the first patch.</summary>
    internal sealed class BureaucracyMembers
    {
        public Type ManagerType;
        public FieldInfo ManagerInstance, Facilities, FacilityUpgrade, FacilityIsPriority;
        public MethodInfo GetFacilityByName, SetPriority, DrawWarningDialog, EventProgress;
        public ConstructorInfo FacilityConstructor, EventConstructor;
        public PropertyInfo FacilityUpgrading;
        public FieldInfo EventFacilityId, EventRemaining, EventOriginalCost, EventLevelRequested;
        public FieldInfo SettingsInstance, HandleKscUpgrades, MenuTarget;
    }

    /// <summary>
    /// The Observatory as a Bureaucracy facility, and everything Bureaucracy has to be told about it. Patches:
    /// <list type="bullet">
    /// <item><c>FacilityManager..ctor</c> (postfix): adds the facility, named "Skywatch Observatory", with no upkeep. The
    /// name is also the key of Bureaucracy's save, so it is fixed and not translated.</item>
    /// <item><c>FacilityUpgradeEvent.GetFacilityById</c> (prefix, returns false for the Observatory only): the project
    /// has no stock facility to look up, and Bureaucracy would throw looking for one.</item>
    /// <item><c>FacilityUpgradeEvent.OnEventCompleted</c> (prefix): the level is raised through Skywatch's own flow;
    /// Bureaucracy then closes the project by itself.</item>
    /// <item><c>FacilityUpgradeEvent.ProgressUpgrade</c> (prefix, returns false for the Observatory only, and only when
    /// Skywatch has no game to apply a level to): keeps the project open without Bureaucracy announcing a completion
    /// and spending the budget on it every day.</item>
    /// <item><c>FacilityMenuOverride.HandleUpgrade</c> (prefix, returns false for the Observatory only): the stock menu's
    /// Upgrade button goes to Skywatch's request instead of Bureaucracy's handler, which expects a stock building.</item>
    /// </list>
    /// A prefix that returns false replaces a Bureaucracy method only for the Observatory's own project or menu; every
    /// other id, building and project runs Bureaucracy's code.
    /// </summary>
    internal sealed class BureaucracyConstruction : ILevelConstruction
    {
        /// <summary>Bureaucracy's name for the facility and the key of its save. Fixed; not a translated text.</summary>
        public const string FacilityName = "Skywatch Observatory";

        /// <summary>The id of the project's upgrade event.</summary>
        public const string FacilityId = "SkywatchObservatory";

        private static BureaucracyMembers _m;
        private static object _loggedGame;

        public static void Bind(BureaucracyMembers members) => _m = members;

        // ----- ILevelConstruction

        public bool Handles
        {
            get
            {
                var handles = ComputeHandles();
                var game = HighLogic.CurrentGame;
                if (game != null && !ReferenceEquals(game, _loggedGame))
                {
                    _loggedGame = game;
                    Log.Info(handles
                        ? "Compatibility: Bureaucracy handles Observatory upgrades in this game"
                        : "Compatibility: Bureaucracy does not handle Observatory upgrades in this game; Skywatch sells them");
                }
                return handles;
            }
        }

        private static bool ComputeHandles()
        {
            if (HighLogic.CurrentGame == null || HighLogic.CurrentGame.Mode != Game.Modes.CAREER) return false;
            var settings = _m.SettingsInstance.GetValue(null);
            if (settings == null || !(bool)_m.HandleKscUpgrades.GetValue(settings)) return false;
            return Facility() != null;
        }

        public ConstructionProject Project(out double remaining)
        {
            remaining = 0;
            var facility = Facility();
            if (facility == null) return null;
            var upgrade = _m.FacilityUpgrade.GetValue(facility);
            if (upgrade == null || !(bool)_m.FacilityUpgrading.GetValue(facility, null)) return null;
            if ((string)_m.EventFacilityId.GetValue(upgrade) != FacilityId) return null;
            remaining = (float)_m.EventRemaining.GetValue(upgrade);
            return new ConstructionProject((int)_m.EventLevelRequested.GetValue(upgrade),
                (bool)_m.FacilityIsPriority.GetValue(facility));
        }

        public void Start(int level, double price)
        {
            var facility = Facility();
            if (facility == null) throw new InvalidOperationException("The Observatory facility is missing");
            // Made as Bureaucracy makes its own (GetFacilityById answers empty for this id), then given the real cost.
            var upgrade = _m.EventConstructor.Invoke(new[] { FacilityId, facility });
            _m.EventRemaining.SetValue(upgrade, (float)price);
            _m.EventOriginalCost.SetValue(upgrade, (float)price);
            _m.EventLevelRequested.SetValue(upgrade, level);
            _m.FacilityUpgrade.SetValue(facility, upgrade);
            _m.FacilityUpgrading.GetSetMethod(true).Invoke(facility, new object[] { true });
        }

        public void Prioritise()
        {
            var facility = Facility();
            if (facility != null) _m.SetPriority.Invoke(_m.ManagerInstance.GetValue(null), new[] { facility, true });
        }

        public void OfferCancel()
        {
            var facility = Facility();
            if (facility != null) _m.DrawWarningDialog.Invoke(_m.ManagerInstance.GetValue(null), new[] { facility });
        }

        /// <summary>The Observatory's facility in the current scene's manager, or null.</summary>
        private static object Facility()
        {
            var manager = _m.ManagerInstance.GetValue(null);
            return manager == null ? null : _m.GetFacilityByName.Invoke(manager, new object[] { FacilityName });
        }

#if DEBUG
        /// <summary>Debug: how many facilities of the current manager carry the Observatory's name.</summary>
        public static int FacilityCount()
        {
            var manager = _m.ManagerInstance.GetValue(null);
            if (manager == null) return 0;
            var count = 0;
            foreach (var facility in (IEnumerable)_m.Facilities.GetValue(manager))
            {
                var name = facility.GetType().GetProperty("Name").GetValue(facility, null) as string;
                if (name == FacilityName) count++;
            }
            return count;
        }

        /// <summary>
        /// Debug: pays the open project off through Bureaucracy's own path (<c>ProgressUpgrade</c>, which completes it,
        /// runs the patches and posts Bureaucracy's message). False if there is no project.
        /// </summary>
        public static bool FinishNow()
        {
            double remaining;
            if (new BureaucracyConstruction().Project(out remaining) == null) return false;
            var upgrade = _m.FacilityUpgrade.GetValue(Facility());
            _m.EventProgress.Invoke(upgrade, new object[] { remaining + 1 });
            return true;
        }
#endif

        // ----- Harmony patches (static; none names a type of Bureaucracy)

        private static void AddFacility(object __instance)
        {
            try
            {
                if (_m.GetFacilityByName.Invoke(__instance, new object[] { FacilityName }) != null) return;
                var facilities = (IList)_m.Facilities.GetValue(__instance);
                facilities.Add(_m.FacilityConstructor.Invoke(new object[] { FacilityName }));
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(BureaucracyConstruction) + "." + nameof(AddFacility), e);
            }
        }

        private static bool NoStockFacility(string id, ref List<UpgradeableFacility> __result)
        {
            try
            {
                if (id != FacilityId) return true;
                __result = new List<UpgradeableFacility>();
                return false;
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(BureaucracyConstruction) + "." + nameof(NoStockFacility), e);
                return true;
            }
        }

        private static bool IsOurs(object upgrade) => (string)_m.EventFacilityId.GetValue(upgrade) == FacilityId;

        private static bool KeepProjectOpen(object __instance, double funding, ref float __result)
        {
            try
            {
                // With a game to apply the level to, Bureaucracy runs as it does for any building.
                if (!IsOurs(__instance) || SkywatchScenario.Instance != null) return true;
                // No Skywatch in this scene: the project stays open, unpaid, and the funds go on to the next project.
                __result = (float)funding;
                return false;
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(BureaucracyConstruction) + "." + nameof(KeepProjectOpen), e);
                return true;
            }
        }

        private static bool Completed(object __instance)
        {
            try
            {
                if (!IsOurs(__instance)) return true;
                // False (no game to apply it to) leaves the project open for the next time Skywatch is there.
                return LevelUpgrade.CompleteConstruction((int)_m.EventLevelRequested.GetValue(__instance));
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(BureaucracyConstruction) + "." + nameof(Completed), e);
                return true;
            }
        }

        private static readonly FieldInfo MenuHost =
            typeof(KSCFacilityContextMenu).GetField("host", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static bool HandleUpgrade(object __instance)
        {
            try
            {
                var menu = _m.MenuTarget.GetValue(__instance) as KSCFacilityContextMenu;
                if (menu == null || MenuHost == null || !(MenuHost.GetValue(menu) is ObservatoryBuilding)) return true;
                LevelUpgrade.Request();
                return false;
            }
            catch (Exception e)
            {
                Patches.PatchRegistry.ReportError(nameof(BureaucracyConstruction) + "." + nameof(HandleUpgrade), e);
                return true;
            }
        }
    }
}
