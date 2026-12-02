#if DEBUG
using Skywatch.Core.Diagnostics;
using Skywatch.Observatory;
using UnityEngine;

namespace Skywatch.Dev.SelfTests
{
    /// <summary>
    /// The game's funds icon can be found for the window's text: its atlas and the rectangle of the "Funds" sprite, by the
    /// same code the window draws with. The rectangle is written to the log. Reads only.
    /// </summary>
    internal sealed class FundsIconResolvableTest : ISelfTest
    {
        public string Id => "funds-icon-resolvable";

        public bool CanRun(GameScenes scene) => true;

        public SelfTestResult Run()
        {
            Texture sheet;
            Rect uv;
            if (!FundsIcon.TryGet(out sheet, out uv))
                return SelfTestResult.Fail(Id, FundsIcon.Problem ?? "the icon is not available yet");
            Log.Debug($"Funds icon: atlas {sheet.width}x{sheet.height}, uv x={uv.x:0.###} y={uv.y:0.###} " +
                      $"w={uv.width:0.###} h={uv.height:0.###}, aspect {FundsIcon.Aspect:0.##}.");
            return SelfTestResult.Pass(Id);
        }
    }
}
#endif
