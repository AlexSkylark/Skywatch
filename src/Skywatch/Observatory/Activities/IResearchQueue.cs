namespace Skywatch.Observatory.Activities
{
    /// <summary>
    /// A research queue that pays the game's science out over time, instead of it being added when it is earned. Set on
    /// <see cref="ScienceAwards.Queue"/> by the integration of the mod that provides it, only while that integration is
    /// active. Skywatch knows nothing of the mod behind it; the rules are Core's.
    /// </summary>
    internal interface IResearchQueue
    {
        /// <summary>True when the game that is loaded has the queue at all.</summary>
        bool Exists { get; }

        /// <summary>True when the science of the game that is loaded goes through the queue.</summary>
        bool TakesScience { get; }

        /// <summary>True when the queue runs in this scene and its saved entries are loaded.</summary>
        bool Ready { get; }

        /// <summary>Adds science to the queue under its subject. Only while <see cref="Ready"/>.</summary>
        void Add(ScienceSubject subject, double science);
    }
}
