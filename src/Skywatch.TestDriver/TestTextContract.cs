using Contracts;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Stands in for another mod's contract: the body is in a field of its own type, in the text, or both. The game
    /// finds every Contract subclass, so it refuses to generate unless a scenario asks for it.
    /// </summary>
    public sealed class TestTextContract : Contract
    {
        internal static bool Enabled;
        internal static string Text;
        internal static CelestialBody Body;

        private CelestialBody _subject;
        private string _title;

        public override bool MeetRequirements() => Enabled;

        protected override bool Generate()
        {
            if (!Enabled) return false;
            _subject = Body;
            _title = Text;
            return true;
        }

        protected override string GetTitle() => _title;

        protected override string GetHashString() => "SkywatchTest" + _title + (_subject != null ? _subject.bodyName : "");

        protected override void OnSave(ConfigNode node) => node.AddValue("title", _title);

        protected override void OnLoad(ConfigNode node) => _title = node.GetValue("title");

        /// <summary>One candidate with this text and body; null if the filter (or the game) refused it.</summary>
        internal static Contract Candidate(string text, CelestialBody body = null)
        {
            Enabled = true;
            Text = text;
            Body = body;
            try
            {
                return Contract.Generate(typeof(TestTextContract), ContractPrestige.Trivial, 1, State.Generated);
            }
            finally
            {
                Enabled = false;
            }
        }
    }
}
