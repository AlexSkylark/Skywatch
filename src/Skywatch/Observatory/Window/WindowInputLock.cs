using UnityEngine;

namespace Skywatch.Observatory.Window
{
    /// <summary>
    /// The input lock the Observatory window holds while the mouse is over it, so clicks do not reach the Space Center or the
    /// Tracking Station behind it. The lock id is frozen (the game lists locks by it).
    /// </summary>
    internal sealed class WindowInputLock
    {
        private const string LockId = "SkywatchObservatoryWindow";
        private bool _set;

        /// <summary>Locks while <paramref name="over"/> is true and unlocks when it turns false; no call to the game when nothing changes.</summary>
        public void Follow(bool over)
        {
            if (over && !_set)
            {
                // Never KSC_UI together with TIMEWARP: the Space Center pauses time when KSC_ALL is locked.
                var locks = HighLogic.LoadedScene == GameScenes.SPACECENTER
                    ? ControlTypes.KSC_FACILITIES | ControlTypes.CAMERACONTROLS
                    : ControlTypes.MAP_UI | ControlTypes.CAMERACONTROLS | ControlTypes.TARGETING;
                InputLockManager.SetControlLock(locks, LockId);
                _set = true;
            }
            else if (!over && _set)
            {
                Release();
            }
        }

        public void Release()
        {
            InputLockManager.RemoveControlLock(LockId);
            _set = false;
        }
    }
}
