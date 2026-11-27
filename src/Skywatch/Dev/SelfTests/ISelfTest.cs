#if DEBUG
using Skywatch.Core.Diagnostics;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// One read-only in-game check (Debug builds only). Expected state comes from Core, observed state
    /// from the game; a check compares the two and never changes anything.
    /// </summary>
    internal interface ISelfTest
    {
        /// <summary>Stable kebab-case id, parsed by tools/lastlog.sh.</summary>
        string Id { get; }

        /// <summary>False if the check makes no sense in this scene; skipped checks log nothing.</summary>
        bool CanRun(GameScenes scene);

        /// <summary>The result, or null if there is nothing to check right now (skipped: no log line).</summary>
        SelfTestResult Run();
    }
}
#endif
