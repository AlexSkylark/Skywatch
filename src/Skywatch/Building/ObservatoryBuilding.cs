using System;
using KSP.UI;
using KSP.UI.Screens;
using KSP.UI.TooltipTypes;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Text;
using Skywatch.Observatory.Window;
using UnityEngine;

namespace Skywatch.Building
{
    /// <summary>
    /// The clickable Observatory, in the Space Center only. A stock building without a stock upgradeable facility:
    /// the level is Skywatch's, so the game has nothing to save, cheat or charge. It holds no rule: a click opens the
    /// window and the menu's Upgrade button goes to <see cref="LevelUpgrade"/>.
    /// </summary>
    internal sealed class ObservatoryBuilding : SpaceCenterBuilding
    {
        public const string FacilityName = "SkywatchObservatory";

        /// <summary>The game finished setting the building up: it can be hovered and clicked.</summary>
        public bool Ready { get; private set; }

        /// <summary>What a click does; called once the game has set the building up.</summary>
        public Action SetUp;

        protected override void OnStart()
        {
            try
            {
                Ready = true;
                SetUp?.Invoke();
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryBuilding.OnStart");
            }
        }

        protected override void OnClicked()
        {
            try
            {
                if (ObservatoryWindow.Instance != null) ObservatoryWindow.Instance.Open();
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryBuilding.OnClicked");
            }
        }

        // The stock menu with our own answer to its buttons: the stock one would charge and upgrade by itself.
        protected override AnchoredDialog OnContextMenuSpawn()
        {
            Despawntooltip();
            InputLockManager.SetControlLock(ControlTypes.KSC_FACILITIES, MenuLockId);
            return KSCFacilityContextMenu.Create(this, OnMenuDismissed);
        }

        private string MenuLockId => buildingInfoName + "_ContextMenu";

        private void OnMenuDismissed(KSCFacilityContextMenu.DismissAction action)
        {
            try
            {
                if (action == KSCFacilityContextMenu.DismissAction.Enter) EnterBuilding();
                else if (action == KSCFacilityContextMenu.DismissAction.Upgrade) LevelUpgrade.Request();
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryBuilding.OnMenuDismissed");
            }
            finally
            {
                InputLockManager.RemoveControlLock(MenuLockId);
            }
        }

        /// <summary>What the stock Start() needs before it runs.</summary>
        public void Prepare(Tooltip_TitleAndText tooltip)
        {
            facilityName = FacilityName;
            buildingInfoName = ObservatoryText.BuildingName;
            buildingDescription = ObservatoryText.BuildingDescription;
            destructibles = new DestructibleBuilding[0];
            buildingRenderers = new MeshRenderer[0];
            tooltipPrefab = tooltip;
        }
    }
}
