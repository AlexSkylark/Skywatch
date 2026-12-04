#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using UnityEngine.Profiling;
using Skywatch.Config;
using Skywatch.Observatory.Window;

namespace Skywatch.Dev
{
    /// <summary>
    /// Measures Skywatch's own time and managed allocation per call, for the quality pass (docs/specs/v0.1-quality-pass.md).
    /// Development builds only, and only when the game starts with -skywatch-perf: it patches the entry points the game calls
    /// (lifecycle methods, event handlers, Harmony patches, a few one-time loaders) with a Harmony prefix and finalizer.
    /// Numbers are inclusive of what the method calls; <see cref="Entry.TopTicks"/> counts only outermost calls.
    /// </summary>
    internal static class PerfProbe
    {
        public const string Argument = "-skywatch-perf";
        private const string HarmonyId = "Skywatch.PerfProbe";

        public sealed class Entry
        {
            public string Name;
            public long Calls;
            public long Ticks;
            public long Bytes;
            public long TopTicks;
            public long TopBytes;
            public long MaxTicks;
            public int Collections;
        }

        private struct Mark
        {
            public Entry Entry;
            public long Start;
            public long Heap;
            public int Collections;
            public bool Top;
        }

        private static readonly Dictionary<MethodBase, Entry> ByMethod = new Dictionary<MethodBase, Entry>();
        private static readonly List<Entry> All = new List<Entry>();
        private static readonly HashSet<string> Lifecycle = new HashSet<string>
        {
            "Awake", "Start", "OnDestroy", "OnEnable", "OnDisable", "Update", "LateUpdate", "FixedUpdate", "OnGUI",
            "OnAwake", "OnSave", "OnLoad",
        };
        // One-time work whose cost belongs in the start-up and first-use tables (type name, method name; ".ctor" included).
        private static readonly string[][] OneTime =
        {
            new[] { "PatchRegistry", "ApplyAll" }, new[] { "CompatRegistry", "ApplyAll" },
            new[] { "Bootstrap", "ResearchBodiesInstalled" }, new[] { "SettingsLoader", "Load" },
            new[] { "ObservatoryFonts", "Load" }, new[] { "ObservatorySkin", ".ctor" },
        };

        private static int _depth;
        private static bool _installed;

        public static bool Enabled { get; private set; }
        public static int Depth => _depth;
        public static long InstallTicks { get; private set; }
        public static IList<Entry> Entries => All;

        /// <summary>True when the game was started with -skywatch-perf.</summary>
        public static bool Requested()
        {
            foreach (var argument in Environment.GetCommandLineArgs())
            {
                if (argument == Argument) return true;
            }
            return false;
        }

        /// <summary>Patches the entry points. The first thing Bootstrap does, so start-up is measured too.</summary>
        public static void Install()
        {
            if (_installed || !Requested()) return;
            _installed = true;
            var begin = Stopwatch.GetTimestamp();
            var harmony = new Harmony(HarmonyId);
            var prefix = new HarmonyMethod(typeof(PerfProbe).GetMethod(nameof(Begin), BindingFlags.Static | BindingFlags.NonPublic));
            var finalizer = new HarmonyMethod(typeof(PerfProbe).GetMethod(nameof(End), BindingFlags.Static | BindingFlags.NonPublic));
            const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                          BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var type in typeof(PerfProbe).Assembly.GetTypes())
            {
                if (type.Namespace != null && type.Namespace.StartsWith("Skywatch.Dev", StringComparison.Ordinal)) continue;
                var unity = typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(type) || typeof(ScenarioModule).IsAssignableFrom(type);
                var patch = type.Namespace == "Skywatch.Patches";
                foreach (var method in type.GetMethods(Declared))
                    TryPatch(harmony, prefix, finalizer, method, Wanted(type, method, unity, patch));
                foreach (var constructor in type.GetConstructors(Declared))
                    TryPatch(harmony, prefix, finalizer, constructor, IsOneTime(type, ".ctor"));
            }
            // The probe measures its own cost with this method.
            TryPatch(harmony, prefix, finalizer, typeof(PerfProbe).GetMethod(nameof(Calibration), BindingFlags.Static | BindingFlags.NonPublic), true);
            Enabled = true;
            InstallTicks = Stopwatch.GetTimestamp() - begin;
        }

        private static bool Wanted(Type type, MethodInfo method, bool unity, bool patch)
        {
            if (method.IsAbstract || method.IsSpecialName || method.ContainsGenericParameters) return false;
            if (IsOneTime(type, method.Name)) return true;
            if (patch) return method.Name == "Prefix" || method.Name == "Postfix";
            if (!unity || method.IsStatic) return false;
            if (Lifecycle.Contains(method.Name)) return true;
            return method.Name.Length > 2 && method.Name.StartsWith("On", StringComparison.Ordinal) && char.IsUpper(method.Name[2]);
        }

        private static bool IsOneTime(Type type, string method)
        {
            foreach (var pair in OneTime)
            {
                if (pair[0] == type.Name && pair[1] == method) return true;
            }
            return false;
        }

        private static void TryPatch(Harmony harmony, HarmonyMethod prefix, HarmonyMethod finalizer, MethodBase method, bool wanted)
        {
            if (!wanted || method == null) return;
            try
            {
                var entry = new Entry { Name = (method.DeclaringType != null ? method.DeclaringType.Name : "?") + "." + method.Name };
                harmony.Patch(method, prefix: prefix, finalizer: finalizer);
                ByMethod[method] = entry;
                All.Add(entry);
            }
            catch (Exception e)
            {
                Log.Warn("PerfProbe: could not patch " + method + ": " + e.Message);
            }
        }

        /// <summary>Zeroes every counter; the next window starts here.</summary>
        public static void Reset()
        {
            // Called between frames, when no probed method is running: a depth left over by an earlier call is not real.
            _depth = 0;
            foreach (var entry in All)
            {
                entry.Calls = entry.Ticks = entry.Bytes = entry.TopTicks = entry.TopBytes = entry.MaxTicks = 0;
                entry.Collections = 0;
            }
        }

        /// <summary>Times a piece of code that no patch can wrap (the method already running when the probe installs).</summary>
        public static long Manual(string name, long start)
        {
            var ticks = Stopwatch.GetTimestamp() - start;
            var entry = All.Find(e => e.Name == name);
            if (entry == null)
            {
                entry = new Entry { Name = name };
                All.Add(entry);
            }
            entry.Calls++;
            entry.Ticks += ticks;
            entry.TopTicks += ticks;
            return ticks;
        }

        // Do-nothing method the driver calls to learn what one probed call costs.
        internal static void Calibration() { }

        private static void Begin(MethodBase __originalMethod, out Mark __state)
        {
            __state = default;
            if (!ByMethod.TryGetValue(__originalMethod, out var entry)) return;
            __state.Entry = entry;
            __state.Top = _depth == 0;
            _depth++;
            __state.Collections = GC.CollectionCount(0);
            __state.Heap = Profiler.GetMonoUsedSizeLong();
            __state.Start = Stopwatch.GetTimestamp();
        }

        private static Exception End(Exception __exception, Mark __state)
        {
            var entry = __state.Entry;
            if (entry == null) return __exception;
            var ticks = Stopwatch.GetTimestamp() - __state.Start;
            var bytes = Profiler.GetMonoUsedSizeLong() - __state.Heap;
            var collections = GC.CollectionCount(0) - __state.Collections;
            _depth--;
            entry.Calls++;
            entry.Ticks += ticks;
            if (ticks > entry.MaxTicks) entry.MaxTicks = ticks;
            entry.Collections += collections;
            // A collection inside the call makes the heap difference meaningless: count it as a collection, not as bytes.
            if (collections == 0 && bytes > 0) entry.Bytes += bytes;
            if (__state.Top)
            {
                entry.TopTicks += ticks;
                if (collections == 0 && bytes > 0) entry.TopBytes += bytes;
            }
            return __exception;
        }
    }
}
#endif
