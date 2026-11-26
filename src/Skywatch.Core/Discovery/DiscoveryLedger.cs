using System;
using System.Collections.Generic;
using System.Linq;

namespace Skywatch.Core.Discovery
{
    /// <summary>
    /// Per-body discovery state for one save game. Pure data + rules; persistence is done by
    /// the KSP layer (SkywatchScenario) through <see cref="Export"/> and <see cref="Load"/>.
    /// </summary>
    public sealed class DiscoveryLedger
    {
        private readonly Dictionary<string, DiscoveryState> _states =
            new Dictionary<string, DiscoveryState>(StringComparer.Ordinal);

        /// <summary>Raised as (bodyName, oldState, newState) whenever a state changes.</summary>
        public event Action<string, DiscoveryState, DiscoveryState> StateChanged;

        public int Count => _states.Count;

        public IEnumerable<string> BodyNames => _states.Keys;

        public bool IsRegistered(string bodyName) => _states.ContainsKey(bodyName);

        /// <summary>
        /// Adds a body with its initial state. Does nothing if it is already registered,
        /// so calling this after <see cref="Load"/> never overwrites saved progress.
        /// </summary>
        /// <returns>True if the body was newly registered.</returns>
        public bool Register(string bodyName, DiscoveryState initialState)
        {
            if (string.IsNullOrEmpty(bodyName)) throw new ArgumentException("Body name is required.", nameof(bodyName));
            if (_states.ContainsKey(bodyName)) return false;
            _states[bodyName] = initialState;
            return true;
        }

        /// <summary>State of a body; unregistered bodies are treated as Unknown.</summary>
        public DiscoveryState Get(string bodyName)
        {
            return _states.TryGetValue(bodyName, out var state) ? state : DiscoveryState.Unknown;
        }

        /// <summary>
        /// Moves a registered body forward to <paramref name="target"/>.
        /// Discovery never regresses: returns false if the target is not ahead of the current state.
        /// </summary>
        public bool TryAdvance(string bodyName, DiscoveryState target)
        {
            if (!_states.TryGetValue(bodyName, out var current)) return false;
            if (target <= current) return false;
            SetInternal(bodyName, current, target);
            return true;
        }

        /// <summary>Sets any state, including going backwards. Debug tools and cheats only.</summary>
        public void ForceSet(string bodyName, DiscoveryState state)
        {
            if (string.IsNullOrEmpty(bodyName)) throw new ArgumentException("Body name is required.", nameof(bodyName));
            _states.TryGetValue(bodyName, out var current);
            var existed = _states.ContainsKey(bodyName);
            if (existed && current == state) return;
            SetInternal(bodyName, existed ? current : DiscoveryState.Unknown, state);
        }

        /// <summary>Serializable snapshot: (bodyName, stateName), sorted by name for stable saves.</summary>
        public IEnumerable<KeyValuePair<string, string>> Export()
        {
            return _states
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new KeyValuePair<string, string>(kv.Key, kv.Value.ToString()))
                .ToList();
        }

        /// <summary>
        /// Replaces the ledger contents with saved data. Invalid entries are skipped, not fatal:
        /// a corrupted line must never break a player's save.
        /// </summary>
        /// <returns>Human-readable warnings for every skipped entry (to be logged by the caller).</returns>
        public IList<string> Load(IEnumerable<KeyValuePair<string, string>> entries)
        {
            var warnings = new List<string>();
            _states.Clear();
            if (entries == null) return warnings;

            foreach (var entry in entries)
            {
                if (string.IsNullOrEmpty(entry.Key))
                {
                    warnings.Add("Skipped entry with empty body name.");
                    continue;
                }

                if (!TryParseState(entry.Value, out var state))
                {
                    warnings.Add($"Skipped '{entry.Key}': unknown state '{entry.Value}'.");
                    continue;
                }

                if (_states.ContainsKey(entry.Key))
                    warnings.Add($"Duplicate entry for '{entry.Key}'; last value wins.");

                _states[entry.Key] = state;
            }

            return warnings;
        }

        private static bool TryParseState(string value, out DiscoveryState state)
        {
            state = DiscoveryState.Unknown;
            if (string.IsNullOrEmpty(value)) return false;
            // Only accept names, not numbers: "2" in a save file is almost certainly corruption.
            if (char.IsDigit(value[0]) || value[0] == '-') return false;
            return Enum.TryParse(value, true, out state) && Enum.IsDefined(typeof(DiscoveryState), state);
        }

        private void SetInternal(string bodyName, DiscoveryState oldState, DiscoveryState newState)
        {
            _states[bodyName] = newState;
            StateChanged?.Invoke(bodyName, oldState, newState);
        }
    }
}
