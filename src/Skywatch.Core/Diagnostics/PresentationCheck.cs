#if DEBUG
using System.Collections.Generic;
using Skywatch.Core.Discovery;

namespace Skywatch.Core.Diagnostics
{
    /// <summary>
    /// What a self-test observed in the game for one body. Each element is true (the player can see/use it),
    /// false (hidden/blocked) or null (not observable here: wrong scene, the object does not exist, or the
    /// game itself hides it regardless of Skywatch). Null elements are never compared.
    /// </summary>
    public struct ObservedPresentation
    {
        public bool? ShowBody;
        public bool? ShowOrbit;
        public bool? ShowName;
        public bool? Focusable;
        public bool? Targetable;
    }

    /// <summary>
    /// Self-test helper: compares observed presentations with <see cref="BodyPresentation"/> so the in-game
    /// checks never re-implement the visibility table.
    /// </summary>
    public static class PresentationCheck
    {
        /// <summary>
        /// Elements where the observation differs from the expectation, e.g. "orbit shown", "focusable".
        /// Empty if everything observable matches.
        /// </summary>
        public static IList<string> Mismatches(BodyPresentation expected, ObservedPresentation observed)
        {
            var result = new List<string>();
            Compare(result, "body", "shown", "hidden", expected.ShowBody, observed.ShowBody);
            Compare(result, "orbit", "shown", "hidden", expected.ShowOrbit, observed.ShowOrbit);
            Compare(result, "name", "shown", "hidden", expected.ShowName, observed.ShowName);
            Compare(result, "focus", "allowed", "blocked", expected.Focusable, observed.Focusable);
            Compare(result, "target", "allowed", "blocked", expected.Targetable, observed.Targetable);
            return result;
        }

        /// <summary>
        /// Elements the child shows while its parent does not (both observed), e.g. "body", "orbit".
        /// A moon must never be presented above its parent.
        /// </summary>
        public static IList<string> AboveParent(ObservedPresentation child, ObservedPresentation parent)
        {
            var result = new List<string>();
            Above(result, "body", child.ShowBody, parent.ShowBody);
            Above(result, "orbit", child.ShowOrbit, parent.ShowOrbit);
            Above(result, "name", child.ShowName, parent.ShowName);
            Above(result, "focus", child.Focusable, parent.Focusable);
            Above(result, "target", child.Targetable, parent.Targetable);
            return result;
        }

        /// <summary>"Duna (orbit shown, name shown)" for a FAIL detail.</summary>
        public static string Describe(string bodyName, IList<string> problems)
        {
            if (problems == null || problems.Count == 0) return bodyName;
            return bodyName + " (" + string.Join(", ", problems) + ")";
        }

        private static void Compare(List<string> result, string element, string shownWord, string hiddenWord,
            bool expected, bool? observed)
        {
            if (!observed.HasValue || observed.Value == expected) return;
            result.Add(element + " " + (observed.Value ? shownWord : hiddenWord));
        }

        private static void Above(List<string> result, string element, bool? child, bool? parent)
        {
            if (child == true && parent == false) result.Add(element);
        }
    }
}
#endif
