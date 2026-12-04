using System;
using System.Collections;
using System.Reflection;
#if DEBUG
using System.Collections.Generic;
#endif

namespace Skywatch.Compatibility.Mods.Astrogator
{
    /// <summary>
    /// Patches <c>AstrogationModel.CreateTransfers(ITargetable)</c> (postfix). Once Astrogator has built its transfer
    /// list, the rows whose destination is a body unknown to other mods are removed; vessels, asteroids and comets are
    /// untouched. A body gets its row back the next time Astrogator rebuilds the list after its discovery (discovery
    /// itself is not a trigger: Astrogator rebuilds when its window is reopened, the target or the sphere of influence
    /// changes, or the orbit does).
    ///
    /// Astrogator builds the list on its own thread ("Astrogator transfer calculator"), where neither Unity nor Skywatch's
    /// data may be touched: this only reads <see cref="UnknownBodies"/>, which the main thread publishes as a whole. Needs
    /// no lock, because the frame selector of Principia no longer shortens any body list.
    /// </summary>
    internal static class AstrogatorTransfers
    {
        private static PropertyInfo _transfers;
        private static PropertyInfo _destination;

        public static void Bind(PropertyInfo transfers, PropertyInfo destination)
        {
            _transfers = transfers;
            _destination = destination;
        }

        private static void Postfix(object __instance)
        {
            try
            {
                var list = _transfers.GetValue(__instance, null) as IList;
                if (list == null) return;
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    var destination = _destination.GetValue(list[i], null);
                    if (UnknownBodies.IsUnknown(destination)) list.RemoveAt(i);
                }
            }
            catch (Exception e)
            {
                // Fail-open: Astrogator keeps its full list.
                Patches.PatchRegistry.ReportError(nameof(AstrogatorTransfers), e);
            }
        }

#if DEBUG
        /// <summary>
        /// The destinations of a fresh transfer list built from <paramref name="origin"/> on the calling thread (the main
        /// one), so the postfix runs; Astrogator's own state is left alone. Null if the integration is not applied.
        /// </summary>
        public static List<object> BuildTransfers(ITargetable origin)
        {
            if (_transfers == null) return null;
            var model = _transfers.DeclaringType;
            var created = Activator.CreateInstance(model, new object[] { origin });
            var destinations = new List<object>();
            var list = _transfers.GetValue(created, null) as IList;
            if (list == null) return destinations;
            foreach (var transfer in list) destinations.Add(_destination.GetValue(transfer, null));
            return destinations;
        }
#endif
    }
}
