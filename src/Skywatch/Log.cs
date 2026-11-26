using System;

namespace Skywatch
{
    /// <summary>
    /// The only logging entry point for the mod. Every line starts with "[Skywatch]" so
    /// tools/lastlog.sh can pull our output out of KSP.log / Player.log.
    /// </summary>
    internal static class Log
    {
        private const string Prefix = "[Skywatch] ";

        /// <summary>Verbose output. TODO: drive this from a settings file / difficulty option.</summary>
        public static bool DebugEnabled =
#if DEBUG
            true;
#else
            false;
#endif

        public static void Debug(string message)
        {
            if (DebugEnabled) UnityEngine.Debug.Log(Prefix + "[DBG] " + message);
        }

        public static void Info(string message) => UnityEngine.Debug.Log(Prefix + message);

        public static void Warn(string message) => UnityEngine.Debug.LogWarning(Prefix + message);

        public static void Error(string message) => UnityEngine.Debug.LogError(Prefix + message);

        public static void Exception(Exception e, string context = null)
        {
            UnityEngine.Debug.LogError(Prefix + "Exception" + (context != null ? " in " + context : "") + ": " + e.Message);
            UnityEngine.Debug.LogException(e);
        }
    }
}
