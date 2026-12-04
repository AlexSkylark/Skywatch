using System.Collections;
using UnityEngine;

namespace Skywatch.Observatory.Activities
{
    /// <summary>Saves the game one frame later, as stock does after a facility upgrade.</summary>
    internal sealed class SaveLater : MonoBehaviour
    {
        private static SaveLater _pending;

        /// <summary>Schedules one save for the next frame; calls made before it runs share it.</summary>
        public static void Run()
        {
            if (_pending != null) return;
            var go = new GameObject("SkywatchSaveLater");
            _pending = go.AddComponent<SaveLater>();
        }

        private IEnumerator Start()
        {
            yield return null;
            try
            {
                if (HighLogic.CurrentGame != null)
                    GamePersistence.SaveGame("persistent", HighLogic.SaveFolder, SaveMode.OVERWRITE);
            }
            catch (System.Exception e)
            {
                Log.Exception(e, "SaveLater");
            }
            finally
            {
                _pending = null;
                Destroy(gameObject);
            }
        }
    }
}
