using System;
using System.Reflection;
using Contracts;
using HarmonyLib;
using Skywatch.ContractFiltering;

namespace Skywatch.Patches
{
    /// <summary>
    /// Postfix on ConfiguredContract.Initialize(ContractType): refuses an offer whose body is not charted yet, as a failed generation, so
    /// Contract Configurator never offers it (Contract.Generate sees no body yet; the body is picked here). Optional: found by name, no reference.
    /// </summary>
    [HarmonyPatch]
    internal static class ConfiguredContractInitializePatch
    {
        private const string ConfiguredContractType = "ContractConfigurator.ConfiguredContract";

        private static bool _searched;
        private static MethodBase _target;

        /// <summary>ConfiguredContract.Initialize(ContractType), or null without Contract Configurator.</summary>
        public static MethodBase Target()
        {
            if (_searched) return _target;
            _searched = true;
            var type = AccessTools.TypeByName(ConfiguredContractType);
            if (type == null) return null;
            TypePresent = true;

            // Only an instance bool Initialize(ContractType): a look-alike (static, other parameter) is never picked, and
            // two candidates mean the signature is not what this patch was written for, so none is patched.
            MethodBase found = null;
            var candidates = 0;
            foreach (var method in AccessTools.GetDeclaredMethods(type))
            {
                if (method.Name != "Initialize" || method.IsStatic || method.ReturnType != typeof(bool)) continue;
                var parameters = method.GetParameters();
                if (parameters.Length != 1 || parameters[0].ParameterType.Name != "ContractType") continue;
                found = method;
                candidates++;
            }
            if (candidates == 1) _target = found;
            return _target;
        }

        /// <summary>True when Contract Configurator's type exists, whether or not its method was found (valid after <see cref="Target"/>).</summary>
        public static bool TypePresent { get; private set; }

        private static bool Prepare() => Target() != null;

        private static MethodBase TargetMethod() => Target();

        // __0 is Contract Configurator's ContractType; only its name is read, for the log.
        private static void Postfix(Contract __instance, object __0, ref bool __result)
        {
            try
            {
                if (!__result || __instance == null) return;
                var filter = ContractFilterController.Instance;
                if (filter != null && filter.RejectsConfigured(__instance, ContractTypeName(__0))) __result = false;
            }
            catch (Exception e)
            {
                PatchRegistry.ReportError(nameof(ConfiguredContractInitializePatch), e);
            }
        }

        private static string ContractTypeName(object contractType)
        {
            if (contractType == null) return null;
            var traverse = Traverse.Create(contractType);
            return (traverse.Field("name").GetValue() ?? traverse.Property("name").GetValue()) as string;
        }
    }
}
