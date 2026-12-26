using System.Reflection;
using Skywatch.Observatory.Activities;

namespace Skywatch.Compatibility.Mods.Bureaucracy
{
    /// <summary>
    /// Bureaucracy's Research department as Skywatch's research queue. With its option to handle science on, Bureaucracy
    /// takes the science of recovered and transmitted experiments and pays it out of the monthly budget; it hears of that
    /// science through a game event that <c>ResearchAndDevelopment.AddScience</c> does not fire, so Skywatch hands its own
    /// over. No patch: it only calls <c>ResearchManager.NewScienceReceived</c>, as Bureaucracy does.
    ///
    /// Bureaucracy runs in the Space Center, the Tracking Station and flight, and builds its managers anew in each. In any
    /// other scene the static managers are the last scene's, and nothing saves what they are given. In a new scene the
    /// queue must not be used before it has loaded: loading fails on a subject that is already in it.
    /// </summary>
    internal sealed class BureaucracyResearch : IResearchQueue
    {
        private readonly FieldInfo _instance, _progressEvent, _researchInstance, _settingsInstance, _handleScience;
        private readonly MethodInfo _newScienceReceived;

        /// <summary>Finds every member or throws <see cref="CompatMissingException"/>.</summary>
        public BureaucracyResearch(string modNamespace)
        {
            var main = Reflect.Type(modNamespace + "Bureaucracy");
            var research = Reflect.Type(modNamespace + "ResearchManager");
            var settings = Reflect.Type(modNamespace + "SettingsClass");
            _instance = Reflect.Field(main, "Instance");
            _progressEvent = Reflect.Field(main, "progressEvent");
            _researchInstance = Reflect.Field(research, "Instance");
            _newScienceReceived = Reflect.Method(research, "NewScienceReceived", new[] { typeof(float), typeof(ScienceSubject) });
            _settingsInstance = Reflect.Field(settings, "Instance");
            _handleScience = Reflect.Field(settings, "HandleScience");
        }

        /// <summary>Bureaucracy only runs in Career.</summary>
        public bool Exists => HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER;

        public bool TakesScience
        {
            get
            {
                if (!Exists) return false;
                // The settings outlive their scene, so the editor still reads this game's. None yet: the science waits
                // for Bureaucracy.
                var settings = _settingsInstance.GetValue(null);
                return settings == null || (bool)_handleScience.GetValue(settings);
            }
        }

        public bool Ready
        {
            get
            {
                if (!Exists) return false;
                // Unity's null: the component of a scene that has ended is destroyed, the static field still holds it.
                var main = _instance.GetValue(null) as UnityEngine.Object;
                // Set at the end of Bureaucracy.OnLoad, after the queue has been read from the save.
                return main != null && _progressEvent.GetValue(main) != null && _researchInstance.GetValue(null) != null;
            }
        }

        public void Add(ScienceSubject subject, double science) =>
            _newScienceReceived.Invoke(_researchInstance.GetValue(null), new object[] { (float)science, subject });
    }
}
