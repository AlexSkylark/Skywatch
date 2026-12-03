using System;
using System.Collections.Generic;
using Contracts;
using KSP.UI.Screens;
using Skywatch.Core.Discovery;
using Skywatch.Core.Filtering;
using Skywatch.Observatory;
using UnityEngine;
using Skywatch.PerSave;

namespace Skywatch.ContractFiltering
{
    /// <summary>
    /// Keeps Mission Control free of offers about bodies the player has not charted. Core decides
    /// (<see cref="ContractFilterRule"/>); this applies the decision at two points:
    /// - while the game generates a contract (<see cref="Rejects"/>, from the patch), so the generator tries another,
    ///   and while Contract Configurator builds one (<see cref="RejectsConfigured"/>): its bodies are chosen only there;
    /// - on offers that already exist: after the contracts load, when one is offered and when the ledger changes.
    ///   Such a sweep is queued and runs on the next frame, never while the game walks its contract list.
    ///
    /// Added by SkywatchScenario.OnAwake in every scene. Keeps no saved state. Contract systems exist only in Career.
    /// </summary>
    internal sealed class ContractFilterController : MonoBehaviour
    {
        private static readonly HashSet<string> WarnedUnknown = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> WarnedUnreadable = new HashSet<string>(StringComparer.Ordinal);

        private readonly HashSet<Guid> _loggedAccepted = new HashSet<Guid>();
        private readonly HashSet<string> _loggedRejections = new HashSet<string>(StringComparer.Ordinal);
        private DiscoveryLedger _ledger;
        private bool _sweepQueued;

        public static ContractFilterController Instance { get; private set; }

        /// <summary>Candidates refused in this scene (tests and the developer window).</summary>
        public int Rejected { get; private set; }

        /// <summary>Existing offers removed in this scene.</summary>
        public int Removed { get; private set; }

        private void Awake()
        {
            Instance = this;
            try
            {
                GameEvents.Contract.onContractsLoaded.Add(OnContractsLoaded);
                GameEvents.Contract.onOffered.Add(OnOffered);
                var scenario = SkywatchScenario.Instance;
                if (scenario == null) return;
                _ledger = scenario.Ledger;
                _ledger.StateChanged += OnStateChanged;
            }
            catch (Exception e)
            {
                Log.Exception(e, "ContractFilterController.Awake");
            }
        }

        private void OnDestroy()
        {
            GameEvents.Contract.onContractsLoaded.Remove(OnContractsLoaded);
            GameEvents.Contract.onOffered.Remove(OnOffered);
            if (_ledger != null) _ledger.StateChanged -= OnStateChanged;
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Checks every offer again on the next frame (the filter option was turned on, or the options changed). Offers
        /// removed earlier do not come back when it is turned off, and accepted contracts are never touched.
        /// </summary>
        public void RequestSweep() => _sweepQueued = true;

        private void OnContractsLoaded() => _sweepQueued = true;

        // Fires before the game adds the contract to its list: it can only be removed later.
        private void OnOffered(Contract contract) => _sweepQueued = true;

        private void OnStateChanged(string bodyName, DiscoveryState oldState, DiscoveryState newState) =>
            _sweepQueued = true;

        private void Update()
        {
            if (!_sweepQueued) return;
            _sweepQueued = false;
            try
            {
                Sweep();
            }
            catch (Exception e)
            {
                Log.Exception(e, "Contract filter");
            }
        }

        /// <summary>False until the ledger is loaded: an empty ledger would make every body look hidden.</summary>
        private static bool TryGetActive(out SkywatchScenario scenario)
        {
            scenario = SkywatchScenario.Instance;
            return scenario != null && scenario.LedgerReady && FlightGlobals.fetch != null &&
                   ContractFilterRule.IsActive(scenario.Mode, OptionsReader.Current());
        }

        /// <summary>
        /// A contract being generated. True if it must not be offered; what its generation created (rescue kerbals,
        /// tourists, waypoints) is then already cleaned up. A contract that cannot be read is let through.
        /// </summary>
        public bool Rejects(Contract contract)
        {
            var hidden = Refused(contract);
            if (hidden == null) return false;

            // Unregister takes the waypoints away, GenerateFailed the kerbals.
            contract.Unregister();
            contract.GenerateFailed();
            LogRefusal(contract.GetType().Name, hidden);
            return true;
        }

        /// <summary>
        /// A Contract Configurator contract that has just chosen its bodies (ConfiguredContract.Initialize). True if it
        /// must not be offered. Contract Configurator discards it as a failed generation, so nothing is cleaned up here.
        /// </summary>
        /// <param name="contractType">Contract Configurator's name for the contract type, for the log; may be null.</param>
        public bool RejectsConfigured(Contract contract, string contractType)
        {
            var hidden = Refused(contract);
            if (hidden == null) return false;
            var type = contract.GetType().Name;
            LogRefusal(string.IsNullOrEmpty(contractType) ? type : $"{type} {contractType}", hidden);
            return true;
        }

        /// <summary>The hidden body that makes a candidate unacceptable, or null if it may be offered.</summary>
        private HiddenReference Refused(Contract contract)
        {
            if (!TryGetActive(out var scenario)) return null;
            scenario.EnsureAllBodiesKnown();
            var decision = Judge(scenario, contract, ContractStage.Candidate, Bodies());
            if (decision == null || !decision.Remove) return null;
            Rejected++;
            return decision.Hidden;
        }

        // The generators retry every few seconds: one line per type and body is enough.
        private void LogRefusal(string type, HiddenReference hidden)
        {
            if (_loggedRejections.Add(type + "/" + hidden.BodyName))
                Log.Info($"Contracts: refused new {type} ({Reason(hidden)})");
        }

        /// <summary>Core's decision on one contract, or null if it cannot be read (it is then kept).</summary>
        internal static FilterDecision Judge(SkywatchScenario scenario, Contract contract, ContractStage stage,
            IList<FilterBody> bodies)
        {
            try
            {
                var decision = ContractFilterRule.Decide(ContractReader.Read(contract, stage), scenario.Ledger,
                    scenario.Hierarchy, bodies, scenario.Mode, OptionsReader.Current());
                if (decision.UnknownBodies.Count > 0 && WarnedUnknown.Add(contract.GetType().FullName))
                    Log.Warn($"Contracts: {contract.GetType().Name} refers to unknown bodies, ignored: " +
                             string.Join(", ", new List<string>(decision.UnknownBodies).ToArray()));
                return decision;
            }
            catch (Exception e)
            {
                if (WarnedUnreadable.Add(contract.GetType().FullName))
                    Log.Exception(e, $"Contracts: cannot read {contract.GetType().Name}; contracts of this type are kept");
                return null;
            }
        }

        /// <summary>Every body of the game with the names a text can use, in body order.</summary>
        internal static IList<FilterBody> Bodies()
        {
            var result = new List<FilterBody>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var body in FlightGlobals.Bodies)
            {
                if (body == null || !seen.Add(body.bodyName)) continue;
                var display = string.IsNullOrEmpty(body.displayName) ? body.bodyName : body.displayName.LocalizeRemoveGender();
                result.Add(new FilterBody(body.bodyName, display));
            }
            return result;
        }

        private static string Reason(HiddenReference hidden) =>
            $"references {hidden.BodyName}, visible {hidden.VisibleState}, via {(hidden.Source == ReferenceSource.Field ? "field" : "text")}";

        private void Sweep()
        {
            if (!TryGetActive(out var scenario)) return;
            var system = ContractSystem.Instance;
            if (system == null || system.Contracts == null) return;
            scenario.EnsureAllBodiesKnown();

            var bodies = Bodies();
            var doomed = new List<Contract>();
            foreach (var contract in Held(system))
            {
                if (contract == null) continue;
                var state = contract.ContractState;
                if (state != Contract.State.Offered && state != Contract.State.Active) continue;
                var stage = state == Contract.State.Offered ? ContractStage.Offered : ContractStage.Other;
                var decision = Judge(scenario, contract, stage, bodies);
                if (decision == null || decision.Hidden == null) continue;
                if (decision.Remove)
                {
                    doomed.Add(contract);
                    // Another mod may offer the same kind again later: one line per type and body for its offers.
                    if (system.Contracts.Contains(contract) ||
                        _loggedRejections.Add("held/" + contract.GetType().Name + "/" + decision.Hidden.BodyName))
                        Log.Info($"Contracts: removed offer {contract.GetType().Name} ({Reason(decision.Hidden)})");
                }
                else if (_loggedAccepted.Add(contract.ContractGuid))
                {
                    Log.Info($"Contracts: kept accepted {contract.GetType().Name} referencing hidden {decision.Hidden.BodyName}");
                }
            }
            if (doomed.Count == 0) return;

            ClearSelection(doomed);
            foreach (var contract in doomed) Remove(system, contract);
            GameEvents.Contract.onContractsListChanged.Fire();
        }

        /// <summary>
        /// Every contract the player can see: the game's, and those another mod keeps to itself (a copy, safe to
        /// remove from).
        /// </summary>
        internal static List<Contract> Held(ContractSystem system)
        {
            var result = new List<Contract>(system.Contracts);
            foreach (var contract in ContractConfiguratorOffers.Held())
            {
                if (!result.Contains(contract)) result.Add(contract);
            }
            return result;
        }

        /// <summary>
        /// Takes an offer out with no penalty and no trace: a withdrawn contract pays nothing, sends no message and
        /// never reaches the finished list, and removing it at once keeps it out of the save.
        /// </summary>
        private void Remove(ContractSystem system, Contract contract)
        {
            try
            {
                // Withdraw does not check the state itself.
                if (contract.ContractState != Contract.State.Offered) return;
                // Otherwise the game lowers the saved offer weights of contracts the player has seen.
                contract.IgnoresWeight = true;
                contract.Withdraw();
                Removed++;
            }
            catch (Exception e)
            {
                Log.Exception(e, "Contracts: withdrawing " + contract.GetType().Name);
            }
            finally
            {
                if (contract.ContractState == Contract.State.Withdrawn)
                {
                    system.Contracts.Remove(contract);
                    ContractConfiguratorOffers.Forget(contract);
                }
            }
        }

        /// <summary>Mission Control keeps showing the selected contract after it leaves the list.</summary>
        private static void ClearSelection(List<Contract> doomed)
        {
            try
            {
                var window = MissionControl.Instance;
                if (window == null || window.selectedMission == null ||
                    !doomed.Contains(window.selectedMission.contract)) return;
                window.panelView.gameObject.SetActive(false);
                window.ClearInfoPanel();
                window.selectedMission = null;
            }
            catch (Exception e)
            {
                Log.Exception(e, "Contracts: clearing the Mission Control selection");
            }
        }
    }
}
