using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Skywatch.Core.Compatibility;

namespace Skywatch.Compatibility
{
    internal enum IntegrationState
    {
        /// <summary>Not applied yet.</summary>
        Pending = 0,
        NotInstalled = 1,
        Active = 2,

        /// <summary>Some parts are on, some off.</summary>
        Partial = 3,
        Inactive = 4,
    }

    /// <summary>One patch an integration installs. The methods are Skywatch's own static methods, never a target mod's type.</summary>
    internal sealed class PatchSpec
    {
        public PatchSpec(MethodBase target, MethodInfo prefix = null, MethodInfo postfix = null,
            MethodInfo finalizer = null, int priority = HarmonyLib.Priority.Low)
        {
            Target = target;
            Prefix = prefix;
            Postfix = postfix;
            Finalizer = finalizer;
            Priority = priority;
        }

        public MethodBase Target { get; }
        public MethodInfo Prefix { get; }
        public MethodInfo Postfix { get; }
        public MethodInfo Finalizer { get; }
        public int Priority { get; }
    }

    /// <summary>A member of a target mod that is not where the integration expects it.</summary>
    internal sealed class CompatMissingException : Exception
    {
        public CompatMissingException(string what) : base(what + " not found") { }
    }

    /// <summary>
    /// One target mod's adaptation. Written against its members by reflection only: no type of the mod appears in any
    /// signature or field, so a player without the mod never gets a TypeLoadException. Everything an integration (or a
    /// part of it) needs is resolved before its first patch; one missing member turns that part off, with its reason in
    /// the log. Patches are applied by hand under the integration's own Harmony id, never by <c>PatchAll</c>.
    /// </summary>
    internal abstract class Integration
    {
        private readonly List<string> _partsOn = new List<string>();
        private readonly List<string> _partsOff = new List<string>();
        private readonly List<MethodBase> _targets = new List<MethodBase>();
        private readonly List<PatchSpec> _resolved = new List<PatchSpec>();
        private readonly Dictionary<string, string> _failures = new Dictionary<string, string>();

        /// <summary>The mod's name as the log and the Debug tools write it.</summary>
        public abstract string ModName { get; }

        /// <summary>The assembly names the mod can be loaded under (compared exactly, any casing).</summary>
        protected abstract string[] AssemblyNames { get; }

        /// <summary>Resolves the members of the mod, one <see cref="Part"/> per independent piece.</summary>
        protected abstract void Resolve();

        public string HarmonyId => "Skywatch.Compat." + ModName;
        public IntegrationState State { get; private set; } = IntegrationState.Pending;
        public string Reason { get; private set; } = "";
        public IList<string> PartsOn => _partsOn;
        public IList<string> PartsOff => _partsOff;

        /// <summary>The methods this integration patched (empty unless it is active or partly active).</summary>
        public IList<MethodBase> Targets => _targets;

        /// <summary>The reason a part is off, or null.</summary>
        public string FailureOf(string part) => _failures.TryGetValue(part, out var reason) ? reason : null;

        /// <summary>True if the integration (or part of it) is applied.</summary>
        public bool IsApplied => State == IntegrationState.Active || State == IntegrationState.Partial;

#if DEBUG
        /// <summary>Debug: the integration's own buttons in the DevWindow (drawn only while it is applied).</summary>
        public virtual void DrawDevTools() { }

        /// <summary>Debug: one line per integration with its state, then its own buttons.</summary>
        public void DrawDevBlock()
        {
            UnityEngine.GUILayout.Label($"{ModName}: {State}" + (Reason.Length > 0 ? " (" + Reason + ")" : "") +
                                        (PartsOff.Count > 0 ? " [off: " + string.Join(", ", PartsOff) + "]" : ""));
            if (IsApplied) DrawDevTools();
        }
#endif

        /// <summary>Called once the state is known, before the log line: lets the integration publish what it provides.</summary>
        protected virtual void OnApplied() { }

        /// <summary>Called when the mod is loaded but the integration is not applied at all.</summary>
        protected virtual void OnInactive() { }

        /// <summary>Called when the mod is not loaded.</summary>
        protected virtual void OnNotInstalled() { }

        /// <summary>Runs in <see cref="Resolve"/>: resolves one part, whose members are all found or none is applied.</summary>
        protected void Part(string name, Func<List<PatchSpec>> resolve)
        {
            try
            {
                var specs = resolve();
                _resolved.AddRange(specs);
                _partsOn.Add(name);
            }
            catch (CompatMissingException e)
            {
                _partsOff.Add(name);
                _failures[name] = e.Message;
            }
            catch (Exception e)
            {
                _partsOff.Add(name);
                _failures[name] = e.GetType().Name + ": " + e.Message;
            }
        }

        /// <summary>A part that depends on another integration being active turns itself off through this.</summary>
        protected void PartOff(string name, string reason)
        {
            _partsOff.Add(name);
            _failures[name] = reason;
        }

        public void Apply(IEnumerable<string> loadedAssemblyNames, bool forcedOff)
        {
            try
            {
                if (!CompatibleMods.IsLoaded(loadedAssemblyNames, AssemblyNames))
                {
                    State = IntegrationState.NotInstalled;
                    Log.Info($"Compatibility: {ModName} not installed");
                    OnNotInstalled();
                    return;
                }

                if (forcedOff)
                {
                    SetInactive("switched off for testing");
                    return;
                }

                Resolve();
                if (_partsOn.Count == 0)
                {
                    SetInactive(Join(_failures));
                    return;
                }

                var harmony = new Harmony(HarmonyId);
                try
                {
                    foreach (var spec in _resolved)
                    {
                        harmony.Patch(spec.Target, Method(spec.Prefix, spec.Priority), Method(spec.Postfix, spec.Priority),
                            null, Method(spec.Finalizer, spec.Priority));
                        _targets.Add(spec.Target);
                    }
                }
                catch (Exception e)
                {
                    // Never half-installed.
                    harmony.UnpatchAll(HarmonyId);
                    _targets.Clear();
                    SetInactive("could not patch: " + e.Message);
                    return;
                }

                State = _partsOff.Count == 0 ? IntegrationState.Active : IntegrationState.Partial;
                OnApplied();
                Log.Info(State == IntegrationState.Active
                    ? $"Compatibility: {ModName} active"
                    : $"Compatibility: {ModName} partially active: {string.Join(", ", _partsOn)} on; " +
                      $"{string.Join(", ", _partsOff)} off: {Join(_failures)}");
            }
            catch (Exception e)
            {
                try { new Harmony(HarmonyId).UnpatchAll(HarmonyId); } catch (Exception) { }
                _targets.Clear();
                SetInactive(e.GetType().Name + ": " + e.Message);
            }
        }

        private void SetInactive(string reason)
        {
            State = IntegrationState.Inactive;
            Reason = reason;
            _partsOn.Clear();
            Log.Info($"Compatibility: {ModName} inactive: {reason}");
            try
            {
                OnInactive();
            }
            catch (Exception e)
            {
                Log.Exception(e, "Compatibility." + ModName + ".OnInactive");
            }
        }

        private static HarmonyMethod Method(MethodInfo method, int priority) =>
            method == null ? null : new HarmonyMethod(method) { priority = priority };

        private static string Join(Dictionary<string, string> failures)
        {
            var reasons = new List<string>();
            foreach (var pair in failures) reasons.Add(pair.Value);
            return string.Join("; ", reasons);
        }

        /// <summary>True if a patch of this integration is installed on <paramref name="method"/>, by owner.</summary>
        public bool OwnsPatchOn(MethodBase method)
        {
            var info = method != null ? Harmony.GetPatchInfo(method) : null;
            if (info == null) return false;
            foreach (var p in info.Prefixes) if (p.owner == HarmonyId) return true;
            foreach (var p in info.Postfixes) if (p.owner == HarmonyId) return true;
            foreach (var p in info.Finalizers) if (p.owner == HarmonyId) return true;
            return false;
        }
    }

    /// <summary>Finds the members of other mods by name. Everything throws <see cref="CompatMissingException"/> when absent.</summary>
    internal static class Reflect
    {
        public const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                        BindingFlags.Static | BindingFlags.DeclaredOnly;

        /// <summary>A type of a loaded assembly, by full name.</summary>
        public static Type Type(string fullName)
        {
            foreach (var loaded in AssemblyLoader.loadedAssemblies)
            {
                if (loaded == null || loaded.assembly == null) continue;
                Type type;
                try
                {
                    type = loaded.assembly.GetType(fullName, false);
                }
                catch (Exception)
                {
                    continue;
                }
                if (type != null) return type;
            }
            throw new CompatMissingException("type " + fullName);
        }

        /// <summary>A method with exactly these parameter types.</summary>
        public static MethodInfo Method(Type type, string name, Type[] parameters)
        {
            var found = type.GetMethod(name, All, null, parameters, null);
            if (found == null) throw new CompatMissingException($"{type.Name}.{name}({parameters.Length} args)");
            return found;
        }

        /// <summary>The only method of that name; an overloaded name counts as missing.</summary>
        public static MethodInfo MethodNamed(Type type, string name)
        {
            MethodInfo found;
            try
            {
                found = type.GetMethod(name, All);
            }
            catch (AmbiguousMatchException)
            {
                throw new CompatMissingException($"{type.Name}.{name} (ambiguous)");
            }
            if (found == null) throw new CompatMissingException($"{type.Name}.{name}");
            return found;
        }

        public static ConstructorInfo Constructor(Type type, params Type[] parameters)
        {
            var found = type.GetConstructor(All & ~BindingFlags.Static | BindingFlags.Instance, null, parameters, null);
            if (found == null) throw new CompatMissingException($"{type.Name}..ctor({parameters.Length} args)");
            return found;
        }

        public static FieldInfo Field(Type type, string name)
        {
            var found = type.GetField(name, All);
            if (found == null) throw new CompatMissingException($"{type.Name}.{name}");
            return found;
        }

        public static PropertyInfo Property(Type type, string name)
        {
            var found = type.GetProperty(name, All);
            if (found == null) throw new CompatMissingException($"{type.Name}.{name}");
            return found;
        }

        /// <summary>One of Skywatch's own static patch methods, by name. A missing one is a bug: it throws.</summary>
        public static MethodInfo Own(Type owner, string name)
        {
            var found = owner.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (found == null) throw new InvalidOperationException($"{owner.Name}.{name} is not defined");
            return found;
        }
    }
}
