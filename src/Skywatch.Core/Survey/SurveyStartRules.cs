using System.Collections.Generic;
using Skywatch.Core.Discovery;
using Skywatch.Core.Options;
using Skywatch.Core.Settings;

namespace Skywatch.Core.Survey
{
    /// <summary>Why a survey cannot start; the values are in the order the rules are checked.</summary>
    public enum SurveyBlock
    {
        None = 0,
        DiscoveryOff,
        Unavailable,

        /// <summary>The instrument's level does not survey sectors.</summary>
        NoSectors,

        Busy,
        NotEnoughFunds,
    }

    public sealed class SurveyRequest
    {
        public GameModeKind Mode { get; set; }
        public GameOptions Options { get; set; } = GameOptions.Defaults;
        public bool ObservatoryAvailable { get; set; } = true;
        public bool IsSector { get; set; }

        /// <summary>The instrument's level surveys sectors.</summary>
        public bool HasSectors { get; set; }

        public bool Busy { get; set; }
        public double Cost { get; set; }
        public double Funds { get; set; }
    }

    /// <summary>When a survey of the surroundings or of a sector is possible, and what it costs.</summary>
    public static class SurveyStartRules
    {
        /// <summary>
        /// The same for the surroundings and every sector: the level's survey cost times the funds penalty and the save's
        /// price option, free outside Career.
        /// </summary>
        public static double Cost(GameModeKind mode, int level, SkywatchSettings settings, double fundsPenalty,
            GameOptions options) =>
            mode == GameModeKind.Career ? Prices.Funds(settings.Level(level).SurveyCost, fundsPenalty, options) : 0;

        /// <summary>How long a survey takes: the base days over the group's total speed.</summary>
        public static double DurationSeconds(IList<SurveyInstrument> instruments, double baseDays, double daySeconds) =>
            baseDays * daySeconds / InstrumentGroup.TotalSpeed(instruments);

        public static SurveyBlock Check(SurveyRequest request)
        {
            if (!DiscoveryDefaults.HidesBodies(request.Mode, request.Options)) return SurveyBlock.DiscoveryOff;
            if (!request.ObservatoryAvailable) return SurveyBlock.Unavailable;
            if (request.IsSector && !request.HasSectors) return SurveyBlock.NoSectors;
            if (request.Busy) return SurveyBlock.Busy;
            if (request.Cost > 0 && !(request.Funds >= request.Cost)) return SurveyBlock.NotEnoughFunds;
            return SurveyBlock.None;
        }

        /// <summary>The first level of the list that surveys sectors; 0 if none does.</summary>
        public static int FirstSectorLevel(SkywatchSettings settings)
        {
            for (var level = 1; level <= settings.LevelCount; level++)
            {
                if (settings.Level(level).Sectors) return level;
            }
            return 0;
        }
    }
}
