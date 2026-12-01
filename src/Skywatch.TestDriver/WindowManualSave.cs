using System.Collections;
using Skywatch.Core.Discovery;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Leaves a Career save ready for the manual checks of the Observatory window and building, and keeps the game
    /// open in the Space Center: level 2, funds to buy and to observe, and bodies in every state.
    /// </summary>
    internal static partial class Scenarios
    {
        private const string WindowManualFolder = "autotest-manual-window";

        public static IEnumerator WindowManualSave(TestContext test)
        {
            yield return new WaitForSecondsRealtime(3f);
            test.Begin("prepare the save " + WindowManualFolder);
            yield return KspGame.NewGame(WindowManualFolder, Game.Modes.CAREER);
            Funding.Instance.AddFunds(2000000, TransactionReasons.Cheating);
            Reputation.Instance.AddReputation(300, TransactionReasons.Cheating);
            Observatory.Level = 2;

            // Eve with Gilly unknown (faint traces), Jool with several moons and two left to find (faint companions).
            Mod.Ledger.ForceSet("Eve", DiscoveryState.Surveyed);
            Mod.Ledger.ForceSet("Duna", DiscoveryState.Resolved);
            Mod.Ledger.ForceSet("Jool", DiscoveryState.Characterized);
            Mod.Ledger.ForceSet("Laythe", DiscoveryState.Characterized);
            Mod.Ledger.ForceSet("Vall", DiscoveryState.Surveyed);
            Mod.Ledger.ForceSet("Tylo", DiscoveryState.Resolved);
            yield return null;

            yield return OpenWindow(test, true, false);
            Window.MarkDirty();
            yield return new WaitForSecondsRealtime(1.5f);
            Window.Select("Eve");
            yield return new WaitForSecondsRealtime(1f);
            yield return test.Screenshot("manual-eve");
            Window.Select("Jool");
            yield return new WaitForSecondsRealtime(1f);
            yield return test.Screenshot("manual-jool");
            Window.Select(null);
            CloseWindow();
            KspGame.Save();
            test.Note("the game stays open; load " + WindowManualFolder + " from the main menu to start over");
        }
    }
}
