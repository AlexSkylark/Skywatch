using UnityEngine;

namespace Skywatch
{
    /// <summary>
    /// Runs once when KSP loads the assembly. Its log line is the first smoke test:
    /// "[Skywatch] Skywatch x.y.z loaded" in KSP.log means the build pipeline works.
    /// Also a handy first breakpoint for testing the debugger. Applies the Harmony patches once.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class Bootstrap : MonoBehaviour
    {
        private void Awake()
        {
            var version = typeof(Bootstrap).Assembly.GetName().Version;
            Log.Info($"Skywatch {version} loaded");
            DontDestroyOnLoad(this);
            Patches.PatchRegistry.ApplyAll();
        }
    }
}
