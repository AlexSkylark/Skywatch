#if DEBUG
using System.Collections.Generic;
using System.Reflection;
using Skywatch.Core.Diagnostics;
using Skywatch.Observatory.Text;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// Every localization key the layer defines (the string constants of ObservatoryText and ReportText) is in the game's
    /// table: en-us.cfg was loaded and no key was left out of it.
    /// </summary>
    internal sealed class LocalizationKeysPresentTest : ISelfTest
    {
        public string Id => "localization-keys-present";

        public bool CanRun(GameScenes scene) => true;

        public SelfTestResult Run()
        {
            var missing = new List<string>();
            var count = 0;
            foreach (var type in new[] { typeof(ObservatoryText), typeof(ReportText) })
            {
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (!field.IsLiteral || field.FieldType != typeof(string)) continue;
                    var value = (string)field.GetRawConstantValue();
                    if (value == null || !value.StartsWith(Loc.KeyPrefix)) continue;
                    count++;
                    if (!Loc.Has(value)) missing.Add(value);
                }
            }
            if (count == 0) missing.Add("no key constants found");
            return SelfTestResult.FailIfAny(Id, "keys missing from the localizer", missing);
        }
    }
}
#endif
