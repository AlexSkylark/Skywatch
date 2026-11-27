using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.UI.Screens.Mapview;
using KSP.UI.Screens.Mapview.MapContextMenuOptions;
using Skywatch.Visibility;
using UnityEngine;
using UnityEngine.UI;

namespace Skywatch.Patches
{
    /// <summary>
    /// Removes "Set as Target" / "Focus View" from a map context menu before its dialog is built, when Skywatch
    /// blocks them for that body. The dialog is sized for every option it receives; hiding an option afterwards
    /// (CheckAvailable) leaves an empty slot, so a Surveyed body would show a full-size menu with one button.
    ///
    /// Patched on the constructor, not on the static MapContextMenu.Create: Create is a one-line wrapper that the
    /// Mono JIT inlines into its callers, so a patch there is installed but never runs (seen in game).
    /// The CheckAvailable postfixes stay as a second line: they hide an option if the state changes while the
    /// menu is open. Prefix (no skip): only the option list changes. Low priority so other mods' prefixes run first.
    /// </summary>
    [HarmonyPatch(typeof(MapContextMenu), MethodType.Constructor,
        new[] { typeof(string), typeof(IScreenCaster), typeof(Callback), typeof(MapContextMenuOption[]) })]
    internal static class MapContextMenuConstructorPatch
    {
        public static MethodBase Target() =>
            AccessTools.Constructor(typeof(MapContextMenu),
                new[] { typeof(string), typeof(IScreenCaster), typeof(Callback), typeof(MapContextMenuOption[]) });

        private static readonly AccessTools.FieldRef<MapContextMenu, PopupDialog> DialogField =
            AccessTools.FieldRefAccess<MapContextMenu, PopupDialog>("dialog");

        private static readonly MethodInfo SetupTransformMethod =
            AccessTools.Method(typeof(MapContextMenu), "SetupTransform");

        [HarmonyPriority(Priority.Low)]
        private static void Prefix(string header, ref MapContextMenuOption[] options, out int __state)
        {
            __state = 0;
            try
            {
                if (options == null || options.Length == 0) return;
                List<MapContextMenuOption> kept = null;
                for (var i = 0; i < options.Length; i++)
                {
                    if (IsBlocked(options[i]))
                    {
                        if (kept == null)
                        {
                            kept = new List<MapContextMenuOption>(options.Length);
                            for (var j = 0; j < i; j++) kept.Add(options[j]);
                        }
                    }
                    else if (kept != null)
                    {
                        kept.Add(options[i]);
                    }
                }
                if (kept == null) return;
                __state = options.Length - kept.Count;
                Log.Debug($"Context menu '{header}': {__state} blocked option(s) removed.");
                options = kept.ToArray();
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(MapContextMenuConstructorPatch), e);
            }
        }

        /// <summary>
        /// Shrinks the dialog to its content when options were removed. PopupDialog gives every dialog a fixed
        /// minimum height (MultiOptionDialog's default rect is 300x100, applied as LayoutElement.minHeight), which
        /// leaves an empty slot when the menu has fewer buttons. The constructor already positioned the dialog for
        /// the old height, and PopupDialog moves it when its size changes (OnRectTransformDimensionsChange); the menu
        /// would only re-anchor next frame (a one-frame flicker elsewhere, seen in game), so SetupTransform, the
        /// constructor's own positioning step, runs again right away.
        /// </summary>
        private static void Postfix(MapContextMenu __instance, int __state)
        {
            if (__state <= 0) return;
            try
            {
                var dialog = DialogField(__instance);
                if (dialog == null || dialog.popupWindow == null) return;
                var layout = dialog.popupWindow.GetComponent<LayoutElement>();
                if (layout == null) return;

                var before = layout.minHeight;
                layout.minHeight = -1f; // unset: the content decides the height
                var rect = dialog.popupWindow.GetComponent<RectTransform>();
                if (rect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                var root = dialog.GetComponent<RectTransform>();
                if (root != null) LayoutRebuilder.ForceRebuildLayoutImmediate(root);
                if (SetupTransformMethod != null) SetupTransformMethod.Invoke(__instance, null);
                Log.Debug($"Context menu shrunk: minHeight {before} -> content ({(rect != null ? rect.rect.height.ToString("0") : "?")} px).");
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(MapContextMenuConstructorPatch) + ".Postfix", e);
            }
        }

        private static bool IsBlocked(MapContextMenuOption option)
        {
            var setAsTarget = option as SetAsTarget;
            if (setAsTarget != null)
            {
                var body = SetAsTargetCheckAvailablePatch.TargetOf(setAsTarget) as CelestialBody;
                return body != null && !TargetGuard.Allows(body);
            }

            var focus = option as FocusObject;
            if (focus != null)
            {
                var body = FocusObjectCheckAvailablePatch.BodyOf(focus);
                return body != null && PresentationCache.BlocksFocus(body);
            }
            return false;
        }
    }
}
