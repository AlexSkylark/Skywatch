using System;
using System.Collections.Generic;
using Skywatch.Core.Levels;
using Skywatch.Core.Survey;
using UnityEngine;
using Skywatch.Config;
using Skywatch.Observatory.Activities;
using Skywatch.Observatory.Instrument;
using Skywatch.Observatory.Text;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The texts of the window's header and its tabs, built in Update so OnGUI allocates nothing: level and instrument stats,
    /// the running activity, why a survey of the surroundings cannot start, the upgrade row, the observation log and How it works.
    /// </summary>
    internal sealed class StatusPanel
    {
        private readonly List<string> _logLines = new List<string>();
        private readonly List<bool> _logIndented = new List<bool>();
        private readonly List<string> _howLines = new List<string>();

        public string LevelText { get; private set; }
        public string StatsText { get; private set; }

        /// <summary>The running activity's line (title and the rest), or null without one.</summary>
        public string ActivityText { get; private set; }

        public string ActivityTitle { get; private set; }
        public string ActivityRest { get; private set; }
        public Activity RunningActivity { get; private set; }

        /// <summary>Why a survey of the surroundings cannot start now, or null.</summary>
        public string SurveyReason { get; private set; }

        /// <summary>The upgrade button's text (null without one) and why it cannot be used (null if it can).</summary>
        public string UpgradeLabel { get; private set; }

        public string UpgradeReason { get; private set; }
        public GUIContent UpgradeButton { get; } = new GUIContent();

        /// <summary>The observation log, newest report first: each header followed by its indented lines.</summary>
        public IList<string> LogLines => _logLines;

        public IList<bool> LogIndented => _logIndented;
        public IList<string> HowLines => _howLines;

        /// <summary>Header and activity texts, and the survey reason; nothing in a game without discovery.</summary>
        public void Refresh(SkywatchScenario scenario, bool discoveryOff)
        {
            LevelText = null;
            StatsText = null;
            ActivityText = null;
            RunningActivity = null;
            SurveyReason = null;
            UpgradeLabel = null;
            UpgradeButton.text = "";
            UpgradeButton.tooltip = "";
            UpgradeReason = null;
            if (scenario == null || scenario.Observatory == null || discoveryOff) return;

            try
            {
                var capability = KscObservatory.Current().Capability;
                LevelText = ObservatoryText.Level(
                    LevelPurchase.EffectiveLevel(scenario.Observatory.Level, SettingsLoader.Current));
                StatsText = ObservatoryText.Stats(capability.Reach, capability.Speed, capability.ConfirmationCapacity);
                RefreshUpgrade();

                var running = scenario.Observatory.ActivityOf(KscObservatory.Id);
                if (running != null)
                {
                    var now = Planetarium.GetUniversalTime();
                    var total = Math.Max(1e-6, running.EndUT - running.StartUT);
                    var progress = Math.Max(0, Math.Min(1, (now - running.StartUT) / total));
                    var name = running.Kind == ActivityKinds.SurveySector
                        ? running.Region
                        : ReportText.Name(running.TargetBody ?? running.Region);
                    ActivityTitle = ObservatoryText.RunningTitle(running.Kind, name);
                    ActivityRest = ObservatoryText.RunningRest(running.EndUT - now, progress);
                    ActivityText = ActivityTitle + ObservatoryText.Separator + ActivityRest;
                    RunningActivity = running;
                }
                if (running == null || running.Kind != ActivityKinds.SurveySurroundings)
                    SurveyReason = ActivityController.WhyNotSurvey(scenario);
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshPanel");
                LevelText = null;
                StatsText = null;
            }
        }

        /// <summary>The upgrade row; none in a game without discovery.</summary>
        private void RefreshUpgrade()
        {
            var state = LevelUpgrade.CurrentState();
            if (state == null || state.Decision.Currency == PurchaseCurrency.None) return;
            var decision = state.Decision;
            if (state.Project != null)
            {
                // The level shown stays the current one; pressing the button prioritises, then offers to cancel.
                UpgradeLabel = ObservatoryText.UnderConstruction(decision.BuildingLevel);
                UpgradeButton.text = ObservatoryText.UnderConstruction(decision.BuildingLevel) + " · " +
                                     ObservatoryText.ConstructionLeft(state.Remaining) +
                                     (state.Project.IsPriority ? " · " + ObservatoryText.ConstructionPriority : "");
                UpgradeButton.tooltip = ObservatoryText.ConstructionLeft(state.Remaining);
                return;
            }
            if (decision.NextLevel == 0)
            {
                UpgradeReason = ObservatoryText.PurchaseReason(decision.Block, decision.BuildingLevel);
                return;
            }
            UpgradeLabel = ObservatoryText.UpgradeButton(decision.NextLevel);
            UpgradeButton.text = ObservatoryText.UpgradeShort(decision.NextLevel, decision.Currency, decision.Price);
            UpgradeButton.tooltip = ObservatoryText.Price(decision.Currency, decision.Price);
            if (!decision.CanBuy) UpgradeReason = ObservatoryText.PurchaseReason(decision.Block, decision.BuildingLevel);
        }

        /// <summary>The observation log and How it works.</summary>
        public void RefreshLog(SkywatchScenario scenario)
        {
            _logLines.Clear();
            _logIndented.Clear();
            if (scenario == null || scenario.Observatory == null) return;
            try
            {
                var homePlanet = ReportText.Name(ActivityController.HomePlanet(scenario));
                _howLines.Clear();
                _howLines.AddRange(ObservatoryText.HowItWorksLines(homePlanet));
                _howLines.Add(ObservatoryText.Legend);
                _howLines.AddRange(ObservatoryText.LegendLines());
                foreach (var report in scenario.Observatory.Log)
                {
                    _logLines.Add(ReportText.Header(report));
                    _logIndented.Add(false);
                    foreach (var line in ReportText.Lines(report))
                    {
                        _logLines.Add(line);
                        _logIndented.Add(true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RefreshLog");
                _logLines.Clear();
                _logIndented.Clear();
            }
        }
    }
}
