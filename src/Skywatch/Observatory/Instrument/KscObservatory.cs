using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Skywatch.Core.Survey;
using Skywatch.Config;

namespace Skywatch.Observatory.Instrument
{
    /// <summary>
    /// The KSC Observatory as an instrument: always operational, observes from the home world's centre, capability
    /// from its saved level and the Core level table. The first IObservationProvider; telescopes (v0.2) and CactEye
    /// optics (v0.8) are others.
    /// </summary>
    internal sealed class KscObservatory : IObservationProvider
    {
        public const string Id = "ksc-observatory";

        private readonly int _level;
        private readonly SkywatchSettings _settings;

        public KscObservatory(int level, SkywatchSettings settings)
        {
            _level = level;
            _settings = settings;
        }

        public string ProviderId => Id;
        public bool IsOperational => true;

        public ObservationCapability Capability
        {
            get
            {
                var level = _settings.Level(_level);
                var types = level.Sectors ? ObservationTypes.All : ObservationTypes.All & ~ObservationTypes.SectorSurvey;
                return new ObservationCapability(level.Reach, level.Speed, level.Capacity, types);
            }
        }

        public string ObserverBodyName
        {
            get
            {
                var home = FlightGlobals.fetch != null ? FlightGlobals.GetHomeBody() : null;
                return home != null ? home.bodyName : null;
            }
        }

        public SurveyInstrument AsInstrument() => new SurveyInstrument(Id, Capability);

        /// <summary>The current KSC Observatory of the loaded game.</summary>
        public static KscObservatory Current()
        {
            var scenario = SkywatchScenario.Instance;
            var level = scenario != null && scenario.Observatory != null ? scenario.Observatory.Level : 1;
            return new KscObservatory(level, SettingsLoader.Current);
        }
    }
}
