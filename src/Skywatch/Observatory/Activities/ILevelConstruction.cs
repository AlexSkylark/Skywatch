using Skywatch.Core.Levels;

namespace Skywatch.Observatory.Activities
{
    /// <summary>
    /// A construction budget that pays for the Observatory's levels over time, instead of Skywatch charging at once.
    /// Set on <see cref="LevelUpgrade.Construction"/> by the integration of the mod that provides it, only while that
    /// integration is active. Skywatch knows nothing of the mod behind it; the rules are Core's.
    /// </summary>
    internal interface ILevelConstruction
    {
        /// <summary>True when, in the game that is loaded, level upgrades go through the budget.</summary>
        bool Handles { get; }

        /// <summary>The open project for the Observatory, or null. <paramref name="remaining"/> is what is left to pay.</summary>
        ConstructionProject Project(out double remaining);

        /// <summary>Opens a project for <paramref name="level"/> costing <paramref name="price"/>. No funds are taken.</summary>
        void Start(int level, double price);

        /// <summary>Makes the open project the priority one.</summary>
        void Prioritise();

        /// <summary>Shows the budget's own dialog to cancel the open project.</summary>
        void OfferCancel();
    }
}
