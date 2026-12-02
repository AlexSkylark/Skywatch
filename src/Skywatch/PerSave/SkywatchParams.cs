using System.Reflection;
using Skywatch.Core.Options;
using Skywatch.PerSave;
using UnityEngine;

namespace Skywatch
{
    /// <summary>
    /// The options of a save (docs/specs/v0.1-per-save-options.md), drawn by the game in the Skywatch section of the
    /// difficulty settings and saved by it in the save's PARAMETERS node, under a child node named after this class.
    ///
    /// DO NOT RENAME THIS CLASS, nor its members: the game finds the saved values by those names, and a renamed one
    /// loses every value players saved. A save without the node gets the values below, which are the behaviour Skywatch
    /// had before the options existed.
    ///
    /// Only values live here. The rules are Core's (<see cref="GameOptions"/>); the game's parameters object is replaced
    /// whenever the dialog closes or another save loads, so nothing keeps an instance of this class: read it again with
    /// <see cref="OptionsReader.Current"/> every time.
    /// </summary>
    public class SkywatchParams : GameParameters.CustomParameterNode
    {
        private const float Min = (float)GameOptions.MinFactor;
        private const float Max = (float)GameOptions.MaxFactor;

        // Twelve positions from 25% to 300%, one every 25%.
        private const int Steps = 12;

        [GameParameters.CustomParameterUI("#LOC_Skywatch_Options_Discovery",
            toolTip = "#LOC_Skywatch_Options_Discovery_Tip")]
        public bool discovery = true;

        [GameParameters.CustomParameterUI("#LOC_Skywatch_Options_HomeStarPlanets",
            toolTip = "#LOC_Skywatch_Options_HomeStarPlanets_Tip")]
        public bool homeStarPlanets = false;

        [GameParameters.CustomParameterUI("#LOC_Skywatch_Options_FilterContracts",
            toolTip = "#LOC_Skywatch_Options_FilterContracts_Tip", gameMode = GameParameters.GameMode.CAREER)]
        public bool filterContracts = true;

        private float _rewards = 1f;
        private float _prices = 1f;

        // Properties, not fields: the dialog's slider is continuous and these setters put it on the 25% steps.
        // The game reads and writes them by name like fields.
        [GameParameters.CustomFloatParameterUI("#LOC_Skywatch_Options_Rewards",
            toolTip = "#LOC_Skywatch_Options_Rewards_Tip", minValue = Min, maxValue = Max, stepCount = Steps,
            displayFormat = "P0")]
        public float rewards
        {
            get { return _rewards; }
            set { _rewards = OnStep(value); }
        }

        [GameParameters.CustomFloatParameterUI("#LOC_Skywatch_Options_Prices",
            toolTip = "#LOC_Skywatch_Options_Prices_Tip", minValue = Min, maxValue = Max, stepCount = Steps,
            displayFormat = "P0")]
        public float prices
        {
            get { return _prices; }
            set { _prices = OnStep(value); }
        }

        public override string Title => OptionsText.Title;

        // Hidden in every mode while Skywatch is off for the session (ResearchBodies installed); the saved values stay.
        public override GameParameters.GameMode GameMode =>
            Bootstrap.Disabled ? GameParameters.GameMode.NONE
                : GameParameters.GameMode.CAREER | GameParameters.GameMode.SCIENCE;

        // The stock presets set only multipliers and starting funds; none of these options follows them.
        public override bool HasPresets => false;

        // Unique to Skywatch: a section's id is shared by every mod that uses the same one.
        public override string Section => "Skywatch";

        public override string DisplaySection => OptionsText.Section;

        public override int SectionOrder => 10;

        /// <summary>
        /// Discovery and the home star's planets are chosen when the game is created: greyed (not hidden, so the player
        /// can see how the save was made) everywhere else. With discovery off the rest has no effect and is greyed too.
        /// </summary>
        public override bool Interactible(MemberInfo member, GameParameters parameters)
        {
            try
            {
                var name = member.Name;
                var creating = HighLogic.LoadedScene == GameScenes.MAINMENU;
                if (name == nameof(discovery)) return creating;
                if (!discovery) return false;
                if (name == nameof(homeStarPlanets)) return creating;
                return true;
            }
            catch (System.Exception e)
            {
                Log.Exception(e, "SkywatchParams.Interactible");
                return true;
            }
        }

        /// <summary>
        /// The nearest step of 25% for a value in range. A value outside the range, or not a number, is kept as it is so
        /// the reader can report it and fall back to the default instead of hiding it.
        /// </summary>
        private static float OnStep(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < Min - 1e-3f || value > Max + 1e-3f) return value;
            var step = (float)GameOptions.FactorStep;
            return Mathf.Clamp(Mathf.Round(value / step) * step, Min, Max);
        }
    }
}
