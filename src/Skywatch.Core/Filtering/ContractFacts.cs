using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Filtering
{
    /// <summary>Where a contract is in its life, as far as the filter cares.</summary>
    public enum ContractStage
    {
        /// <summary>Being generated: not offered yet, and judged like an offer.</summary>
        Candidate = 0,

        /// <summary>Shown in Mission Control, not accepted.</summary>
        Offered = 1,

        /// <summary>Accepted or finished in any way: never touched.</summary>
        Other = 2,
    }

    /// <summary>What the filter knows about one contract.</summary>
    public sealed class ContractFacts
    {
        public ContractFacts(ContractStage stage, IList<string> fieldBodies, IList<string> texts,
            DiscoveryState minimumVisibleState = DiscoveryState.Characterized)
        {
            Stage = stage;
            FieldBodies = fieldBodies ?? new List<string>();
            Texts = texts ?? new List<string>();
            MinimumVisibleState = minimumVisibleState;
        }

        public ContractStage Stage { get; }

        /// <summary>bodyName of every body held by the contract and its parameters; duplicates are allowed.</summary>
        public IList<string> FieldBodies { get; }

        /// <summary>The contract's visible texts, without markup.</summary>
        public IList<string> Texts { get; }

        /// <summary>
        /// The lowest visible state a referenced body may have. Characterized for every contract today; a contract that
        /// is about discovering a body declares a lower one, and Unknown exempts it.
        /// </summary>
        public DiscoveryState MinimumVisibleState { get; }
    }

    /// <summary>The names a body can appear with: the ledger key and the name the player reads.</summary>
    public sealed class FilterBody
    {
        public FilterBody(string name, string displayName)
        {
            Name = name;
            DisplayName = displayName;
        }

        public string Name { get; }
        public string DisplayName { get; }
    }
}
