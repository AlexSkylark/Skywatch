namespace Skywatch.Core.Activities
{
    /// <summary>Where an amount of discovery science goes.</summary>
    public enum ScienceRoute
    {
        /// <summary>Added to the game's science at once.</summary>
        Direct = 0,

        /// <summary>Given to another mod's research queue, which pays it out over time.</summary>
        Queue = 1,

        /// <summary>Kept in the save until the queue can take it.</summary>
        Hold = 2,
    }

    /// <summary>
    /// The route of discovery science in a game whose science goes through a research queue (a budget mod's). Such a queue
    /// does not run in every scene: science earned where it is not running waits, and is never added around it.
    /// </summary>
    public static class ScienceRouting
    {
        /// <summary>Science just earned.</summary>
        /// <param name="takesScience">The queue exists in this game and its option to handle science is on.</param>
        /// <param name="ready">The queue runs in this scene and has loaded.</param>
        public static ScienceRoute ForAward(bool takesScience, bool ready)
        {
            if (!takesScience) return ScienceRoute.Direct;
            return ready ? ScienceRoute.Queue : ScienceRoute.Hold;
        }

        /// <summary>
        /// Science that was held. It was promised to the queue, so it goes there even if the option was switched off
        /// since; only when this game has no queue any more (the mod was removed) is it added directly.
        /// </summary>
        public static ScienceRoute ForHeld(bool queueExists, bool ready)
        {
            if (!queueExists) return ScienceRoute.Direct;
            return ready ? ScienceRoute.Queue : ScienceRoute.Hold;
        }
    }
}
