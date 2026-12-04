using System;
using KSP.UI.Screens;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The Observatory's button in the game's application launcher. The launcher keeps mod buttons across scenes, so the
    /// owner removes it on Unreadifying and on destroy. Every call is safe when the launcher or the button is not there.
    /// </summary>
    internal sealed class ToolbarButton
    {
        private readonly Callback _on;
        private readonly Callback _off;

        public ToolbarButton(Callback on, Callback off)
        {
            _on = on;
            _off = off;
        }

        /// <summary>The launcher's button, or null while there is none.</summary>
        public ApplicationLauncherButton Button { get; private set; }

        public void Add()
        {
            if (Button != null || ApplicationLauncher.Instance == null) return;
            try
            {
                Button = ApplicationLauncher.Instance.AddModApplication(
                    _on, _off, null, null, null, null,
                    ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.TRACKSTATION,
                    ToolbarIcon.Get());
                Log.Debug($"Observatory button added in {HighLogic.LoadedScene}.");
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.AddButton");
            }
        }

        public void Remove()
        {
            if (Button == null) return;
            try
            {
                if (ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(Button);
                Log.Debug("Observatory button removed.");
            }
            catch (Exception e)
            {
                Log.Exception(e, "ObservatoryWindow.RemoveButton");
            }
            Button = null;
        }

        /// <summary>Shows the button pressed, without raising its callback.</summary>
        public void SetOn()
        {
            if (Button != null) Button.SetTrue(false);
        }

        /// <summary>Shows the button released, without raising its callback.</summary>
        public void SetOff()
        {
            if (Button != null) Button.SetFalse(false);
        }
    }
}
