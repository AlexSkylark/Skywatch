using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Contracts;
using HarmonyLib;

namespace Skywatch.ContractFiltering
{
    /// <summary>
    /// Contract Configurator keeps the contracts it offers in a list of its own, not in the game's contract system,
    /// and replaces Mission Control with one that shows them. This reads that list by reflection, so the mod stays
    /// optional. If the list cannot be found (another version of the mod), a warning is logged once and only the
    /// game's own offers are filtered.
    /// </summary>
    internal static class ContractConfiguratorOffers
    {
        private const string PreLoaderType = "ContractConfigurator.ContractPreLoader";

        private static bool _searched;
        private static PropertyInfo _instance;
        private static FieldInfo _contracts;

        /// <summary>The offers it holds now (a copy); empty without Contract Configurator.</summary>
        public static List<Contract> Held()
        {
            var result = new List<Contract>();
            try
            {
                var list = List();
                if (list == null) return result;
                foreach (var item in list)
                {
                    if (item is Contract contract) result.Add(contract);
                }
            }
            catch (Exception e)
            {
                Unavailable(e.Message);
            }
            return result;
        }

        /// <summary>Takes a contract out of its list, if withdrawing did not already.</summary>
        public static void Forget(Contract contract)
        {
            try
            {
                var list = List();
                if (list != null && list.Contains(contract)) list.Remove(contract);
            }
            catch (Exception e)
            {
                Unavailable(e.Message);
            }
        }

        private static IList List()
        {
            if (!_searched)
            {
                _searched = true;
                var type = AccessTools.TypeByName(PreLoaderType);
                if (type == null) return null;
                _instance = type.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                _contracts = type.GetField("contracts", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_instance == null || _contracts == null) Unavailable("its offer list was not found");
                else Log.Info("Contracts: Contract Configurator found; its offers are filtered too.");
            }
            if (_instance == null || _contracts == null) return null;
            var preLoader = _instance.GetValue(null, null) as UnityEngine.Object;
            return preLoader == null ? null : _contracts.GetValue(preLoader) as IList;
        }

        private static void Unavailable(string why)
        {
            if (_instance == null && _contracts == null && !_searched) return;
            _instance = null;
            _contracts = null;
            Log.Warn($"Contracts: Contract Configurator offers are not filtered: {why}.");
        }
    }
}
