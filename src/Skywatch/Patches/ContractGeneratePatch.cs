using System;
using System.Reflection;
using Contracts;
using HarmonyLib;
using Skywatch.ContractFiltering;

namespace Skywatch.Patches
{
    /// <summary>
    /// Refuses a newly generated contract that references a body not yet charted, by turning the result into null: the
    /// game then tries another candidate, and nothing is ever offered. The static Contract.Generate is where every
    /// stock generation path ends; contracts loaded from a save do not pass here (the controller checks those).
    /// A postfix, because the target body is only chosen while generating.
    /// </summary>
    [HarmonyPatch(typeof(Contract), nameof(Contract.Generate), typeof(Type), typeof(Contract.ContractPrestige),
        typeof(int), typeof(Contract.State))]
    internal static class ContractGeneratePatch
    {
        public static MethodBase Target() =>
            AccessTools.Method(typeof(Contract), nameof(Contract.Generate),
                new[] { typeof(Type), typeof(Contract.ContractPrestige), typeof(int), typeof(Contract.State) });

        private static void Postfix(ref Contract __result)
        {
            try
            {
                var filter = ContractFilterController.Instance;
                if (__result != null && filter != null && filter.Rejects(__result)) __result = null;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(ContractGeneratePatch), e);
            }
        }
    }
}
