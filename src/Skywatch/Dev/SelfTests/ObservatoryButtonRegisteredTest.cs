#if DEBUG
using KSP.UI.Screens;
using Skywatch.Core.Diagnostics;
using Skywatch.Observatory.Window;
using UnityEngine;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Exactly one Skywatch button exists in the stock toolbar of the Tracking Station; in the Space Center, one or
    /// none as the entry-point rule says. Counted from the game: every
    /// ApplicationLauncherButton object (inactive ones included, the launcher hides buttons instead of destroying
    /// them) whose icon is the Observatory texture, plus the launcher's own membership check for our button.
    /// </summary>
    internal sealed class ObservatoryButtonRegisteredTest : ISelfTest
    {
        public string Id => "observatory-button-registered";

        public bool CanRun(GameScenes scene) =>
            (scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION) &&
            ObservatoryWindow.Instance != null && ApplicationLauncher.Instance != null;

        public SelfTestResult Run()
        {
            var icon = ToolbarIcon.Get();
            var count = 0;
            foreach (var button in Resources.FindObjectsOfTypeAll<ApplicationLauncherButton>())
            {
                if (button != null && button.sprite != null && button.sprite.texture == icon) count++;
            }

            var own = ObservatoryWindow.Instance.Button;
            if (!ObservatoryWindow.Instance.WantsButton())
            {
                // The launcher keeps removed buttons alive for a while only if something failed to remove them.
                return own == null && count == 0
                    ? SelfTestResult.Pass(Id)
                    : SelfTestResult.Fail(Id, $"no button wanted, {count} Skywatch buttons found");
            }
            if (own == null) return SelfTestResult.Fail(Id, $"window has no button; {count} Skywatch buttons found");
            if (!ApplicationLauncher.Instance.Contains(own, out _))
                return SelfTestResult.Fail(Id, "the window's button is not registered in the launcher");
            if (count != 1) return SelfTestResult.Fail(Id, $"{count} Skywatch buttons found, expected 1");
            return SelfTestResult.Pass(Id);
        }
    }
}
#endif
