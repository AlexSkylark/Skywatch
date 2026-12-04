using System;
using System.Reflection;
using Contracts;
using HarmonyLib;
using Skywatch.ContractFiltering;

namespace Skywatch.Patches
{
    /// <summary>
    /// Refuses a Contract Configurator offer that references a body not yet charted, while Contract Configurator builds
    /// it. Contract Configurator generates an empty template through Contract.Generate (where
    /// <see cref="ContractGeneratePatch"/> sees no body yet) and only picks the target body in
    /// ConfiguredContract.Initialize(ContractType). A postfix there turns the result into false: Contract Configurator
    /// treats that as a failed generation, counts it against the contract type (and backs off that type after repeated
    /// failures) and never offers the contract. Without this, the offer reached Mission Control and was withdrawn on the
    /// next frame, and Contract Configurator generated it again: Mission Control kept rebuilding its lists.
    ///
    /// Contract Configurator is optional: the target is found by name, and without it <see cref="Prepare"/> skips the
    /// patch. Skywatch has no reference to it.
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
