using System.Collections.Generic;
using System.Globalization;
using Skywatch.Core.Data;

namespace Skywatch.Core.Activities
{
    /// <summary>Science waiting for the research queue, by the science subject it was earned on.</summary>
    public sealed class HeldAward
    {
        public HeldAward(string subjectId, double science)
        {
            SubjectId = subjectId;
            Science = science;
        }

        public string SubjectId { get; }

        /// <summary>As it will be paid: the difficulty multiplier is already applied.</summary>
        public double Science { get; }
    }

    /// <summary>
    /// Science earned while the game's research queue was not running (see <see cref="ScienceRouting"/>), oldest subject
    /// first. Saved with the Observatory, so it survives leaving the game before the queue runs again.
    /// </summary>
    public sealed class HeldScience
    {
        public const string NodeName = "HELD_SCIENCE";
        private const string AwardNodeName = "AWARD";

        private readonly List<HeldAward> _awards = new List<HeldAward>();

        public int Count => _awards.Count;

        /// <summary>The next award to hand over, or null.</summary>
        public HeldAward First => _awards.Count > 0 ? _awards[0] : null;

        public IEnumerable<HeldAward> Awards => _awards;

        /// <summary>Holds an amount; a second one for the same subject adds to the first.</summary>
        public void Add(string subjectId, double science)
        {
            if (string.IsNullOrEmpty(subjectId) || !IsAmount(science)) return;
            for (var i = 0; i < _awards.Count; i++)
            {
                if (_awards[i].SubjectId != subjectId) continue;
                _awards[i] = new HeldAward(subjectId, _awards[i].Science + science);
                return;
            }
            _awards.Add(new HeldAward(subjectId, science));
        }

        public void RemoveFirst()
        {
            if (_awards.Count > 0) _awards.RemoveAt(0);
        }

        /// <summary>Null when nothing is held.</summary>
        public DataNode Export()
        {
            if (_awards.Count == 0) return null;
            var node = new DataNode(NodeName);
            foreach (var award in _awards)
            {
                node.AddNode(new DataNode(AwardNodeName)
                    .Add("subject", award.SubjectId)
                    .Add("science", award.Science.ToString("R", CultureInfo.InvariantCulture)));
            }
            return node;
        }

        /// <summary>Loads one HELD_SCIENCE node; bad entries are skipped with warnings.</summary>
        public void Load(DataNode node, IList<string> warnings)
        {
            _awards.Clear();
            if (node == null) return;
            foreach (var award in node.NodesNamed(AwardNodeName))
            {
                var subject = award.Get("subject");
                if (string.IsNullOrEmpty(subject) ||
                    !double.TryParse(award.Get("science"), NumberStyles.Float, CultureInfo.InvariantCulture, out var science) ||
                    !IsAmount(science))
                {
                    warnings.Add("Observatory: corrupted held science skipped.");
                    continue;
                }
                Add(subject, science);
            }
        }

        private static bool IsAmount(double science) => science > 0 && !double.IsInfinity(science);
    }
}
