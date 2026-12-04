using System;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;

namespace Skywatch.Core.Activities
{
    /// <summary>The two activities aimed at one body: Observe (Resolved → Surveyed), Study (Surveyed → Characterized).</summary>
    public enum BodyAction
    {
        Observe = 0,
        Study = 1,
    }

    /// <summary>Why an action cannot start; the values are in the order the rules are checked.</summary>
    public enum ActionBlock
    {
        None = 0,
        DiscoveryOff,
        Unavailable,

        /// <summary>The body has no such action (wrong stage, root star, home world): nothing is shown.</summary>
        NoAction,
        ParentFirst,
        Busy,
        TooFaint,
        NotEnoughFunds,
    }

    /// <summary>What the rules need to know about one action; magnitudes and funds are measured by the caller.</summary>
    public sealed class ActionRequest
    {
        public BodyAction Action { get; set; }
        public string BodyName { get; set; }
        public GameModeKind Mode { get; set; }
        public GameOptions Options { get; set; } = GameOptions.Defaults;
        public bool ObservatoryAvailable { get; set; } = true;
        public bool IsHomeWorld { get; set; }
        public bool IsStar { get; set; }

        /// <summary>True if the parent counts as a star (multi-star packs); a root always does.</summary>
        public bool ParentIsStar { get; set; }

        /// <summary>The instrument already runs an activity, or the body is already someone's target.</summary>
        public bool Busy { get; set; }

        /// <summary>Magnitude now seen from the instrument; null for stars and bodies with unusable data.</summary>
        public double? Magnitude { get; set; }

        public double Reach { get; set; }
        public double Funds { get; set; }

        /// <summary>The game's funds penalty (FundsLossMultiplier); 1 when unknown.</summary>
        public double FundsPenalty { get; set; } = 1;
    }

    public readonly struct ActionCheck
    {
        public ActionCheck(ActionBlock block, string parentName = null, double? margin = null)
        {
            Block = block;
            ParentName = parentName;
            Margin = margin;
        }

        public ActionBlock Block { get; }

        /// <summary>The parent to advance first (<see cref="ActionBlock.ParentFirst"/>).</summary>
        public string ParentName { get; }

        /// <summary>Reach − magnitude when the action is allowed; null for stars.</summary>
        public double? Margin { get; }

        public bool Allowed => Block == ActionBlock.None;
    }

    /// <summary>When Observe and Study are possible, what they cost and how long they take.</summary>
    public static class ActivityRules
    {
        /// <summary>An activity whose evaluation failed this many times is dropped, with no results applied.</summary>
        public const int MaxFailedEvaluations = 2;

        public static bool DropsAfterFailure(int failedAttempts) => failedAttempts >= MaxFailedEvaluations;

        public static string Kind(BodyAction action) =>
            action == BodyAction.Observe ? ActivityKinds.Observe : ActivityKinds.Study;

        public static DiscoveryState SourceStage(BodyAction action) =>
            action == BodyAction.Observe ? DiscoveryState.Resolved : DiscoveryState.Surveyed;

        public static DiscoveryState TargetStage(BodyAction action) =>
            action == BodyAction.Observe ? DiscoveryState.Surveyed : DiscoveryState.Characterized;

        /// <summary>The action a body visible at this stage offers; null if none.</summary>
        public static BodyAction? ActionFor(DiscoveryState visibleState)
        {
            if (visibleState == DiscoveryState.Resolved) return BodyAction.Observe;
            if (visibleState == DiscoveryState.Surveyed) return BodyAction.Study;
            return null;
        }

        /// <summary>The configured cost times the funds penalty and the save's price option; free outside Career.</summary>
        public static double Cost(BodyAction action, GameModeKind mode, SkywatchSettings settings, double fundsPenalty,
            GameOptions options)
        {
            if (mode != GameModeKind.Career) return 0;
            return Prices.Funds(action == BodyAction.Observe ? settings.ObserveCost : settings.StudyCost, fundsPenalty,
                options);
        }

        public static ActionCheck Check(DiscoveryLedger ledger, BodyHierarchy hierarchy, ActionRequest request,
            SkywatchSettings settings)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (hierarchy == null) throw new ArgumentNullException(nameof(hierarchy));
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            if (!DiscoveryDefaults.HidesBodies(request.Mode, request.Options)) return new ActionCheck(ActionBlock.DiscoveryOff);
            if (!request.ObservatoryAvailable) return new ActionCheck(ActionBlock.Unavailable);

            var source = SourceStage(request.Action);
            var parent = hierarchy.GetParent(request.BodyName);
            if (parent == null || request.IsHomeWorld || !ledger.IsRegistered(request.BodyName))
                return new ActionCheck(ActionBlock.NoAction);

            // Visible at the source stage; an own state ahead of it means the parent holds the body back.
            var own = ledger.Get(request.BodyName);
            var visible = DiscoveryVisibility.VisibleState(ledger, hierarchy, request.BodyName);
            if (visible != source || own < source) return new ActionCheck(ActionBlock.NoAction);
            if (own > source) return new ActionCheck(ActionBlock.ParentFirst, parent);

            // A moon never advances past what its parent shows: the result would be hidden by the visibility cap.
            if (!request.ParentIsStar && hierarchy.GetParent(parent) != null &&
                DiscoveryVisibility.VisibleState(ledger, hierarchy, parent) < TargetStage(request.Action))
                return new ActionCheck(ActionBlock.ParentFirst, parent);

            if (request.Busy) return new ActionCheck(ActionBlock.Busy);

            double? margin = null;
            if (!request.IsStar)
            {
                if (!request.Magnitude.HasValue) return new ActionCheck(ActionBlock.TooFaint);
                var m = Observation.Magnitude.Margin(request.Reach, request.Magnitude.Value);
                if (!(m >= 0)) return new ActionCheck(ActionBlock.TooFaint);
                margin = m;
            }

            var cost = Cost(request.Action, request.Mode, settings, request.FundsPenalty, request.Options);
            if (cost > 0 && request.Funds < cost) return new ActionCheck(ActionBlock.NotEnoughFunds, margin: margin);
            return new ActionCheck(ActionBlock.None, margin: margin);
        }

        /// <summary>
        /// Duration multiplier: <see cref="SkywatchSettings.MarginFactorAtLimit"/> at the reach, falling linearly to 1
        /// at <see cref="SkywatchSettings.MarginFactorFullFrom"/>. Stars (no margin) take 1.
        /// </summary>
        public static double MarginFactor(double? margin, SkywatchSettings settings)
        {
            if (!margin.HasValue || double.IsNaN(margin.Value)) return 1;
            var full = settings.MarginFactorFullFrom;
            var m = Math.Max(0, margin.Value);
            if (m >= full) return 1;
            return settings.MarginFactorAtLimit - (settings.MarginFactorAtLimit - 1) * m / full;
        }

        public static double ObserveDays(double? margin, double speed, SkywatchSettings settings) =>
            settings.ObserveBaseDays * MarginFactor(margin, settings) / speed;

        /// <summary>
        /// <c>max(base × √(P ÷ Y), min) × f</c>, capped by the maximum when set, then divided by speed. An unusable
        /// body period counts as the home year (<paramref name="periodFallback"/> is then true).
        /// </summary>
        public static double StudyDays(double bodyPeriod, double homeYear, double? margin, double speed,
            SkywatchSettings settings, out bool periodFallback)
        {
            periodFallback = !IsPeriod(bodyPeriod);
            var ratio = periodFallback || !IsPeriod(homeYear) ? 1 : bodyPeriod / homeYear;
            var days = Math.Max(settings.StudyBaseDays * Math.Sqrt(ratio), settings.StudyMinDays) *
                       MarginFactor(margin, settings);
            if (settings.StudyMaxDays > 0) days = Math.Min(days, settings.StudyMaxDays);
            return days / speed;
        }

        public static bool IsPeriod(double value) => value > 0 && !double.IsInfinity(value);

        /// <summary>
        /// True if an Observe or Study must be stopped: its target's own state is no longer the source stage (a vessel
        /// got there, the state was set by hand or by another mod).
        /// </summary>
        public static bool IsStopped(Activity activity, DiscoveryLedger ledger)
        {
            if (activity == null || ledger == null || !ActivityKinds.TryGetAction(activity.Kind, out var action))
                return false;
            return !ledger.IsRegistered(activity.TargetBody) || ledger.Get(activity.TargetBody) != SourceStage(action);
        }
    }
}
