using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[assembly: KSPAssemblyDependency("Skywatch", 0, 0)]

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Runs one test scenario from the main menu and quits the game (window-manual stays open). Active only when KSP is started with
    /// -skywatch-autotest=&lt;scenario&gt; -skywatch-out=&lt;directory&gt;. Only save folders named autotest-* are touched.
    /// Writes screenshots and result.txt ("PASS" or "FAIL: reason", then one line per check) to the output directory.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class AutoTestDriver : MonoBehaviour
    {
        private const float WatchdogSeconds = 900f;

        private string _scenario;
        private float _deadline;
        private bool _finished;
        private TestContext _context;

        private void Start()
        {
            _scenario = Argument("-skywatch-autotest=");
            var output = Argument("-skywatch-out=");
            if (_scenario == null || output == null)
            {
                _scenario = null;
                Destroy(gameObject);
                return;
            }

            DontDestroyOnLoad(gameObject);
            _deadline = Time.realtimeSinceStartup + WatchdogSeconds;
            _context = new TestContext(output);
            TestContext.Info($"Scenario '{_scenario}', output in {output}.");

            IEnumerator steps = null;
            if (_scenario == "smoke") steps = Scenarios.Smoke(_context);
            else if (_scenario == "archive") steps = Scenarios.Archive(_context);
            else if (_scenario == "building") steps = Scenarios.Building(_context);
            else if (_scenario == "rbconflict") steps = Scenarios.ResearchBodiesConflict(_context);
            else if (_scenario == "survey") steps = Scenarios.Survey(_context);
            else if (_scenario == "observe") steps = Scenarios.Observe(_context);
            else if (_scenario == "sky") steps = Scenarios.SkySectors(_context);
            else if (_scenario == "flight") steps = Scenarios.Flight(_context);
            else if (_scenario == "layout") steps = Scenarios.Layout(_context);
            else if (_scenario == "planets") steps = Scenarios.Planets(_context);
            else if (_scenario == "checklist") steps = Scenarios.Checklist(_context);
            else if (_scenario == "gaps") steps = Scenarios.Gaps(_context);
            else if (_scenario == "clicks") steps = Scenarios.Clicks(_context);
            else if (_scenario == "archive-clicks") steps = Scenarios.ArchiveClicks(_context);
            else if (_scenario == "cc") steps = Scenarios.ContractConfigurator(_context);
            else if (_scenario == "nofilter") steps = Scenarios.NoFilter(_context);
            else if (_scenario == "renamed") steps = Scenarios.Renamed(_context);
            else if (_scenario == "contracts") steps = Scenarios.Contracts_(_context);
            else if (_scenario == "contracts-manual") steps = Scenarios.ContractsManualSave(_context);
            else if (_scenario == "window-manual") steps = Scenarios.WindowManualSave(_context);
#if DEBUG
            else if (_scenario == "balance") steps = Scenarios.Balance(_context, true);
            else if (_scenario == "balance-planets") steps = Scenarios.Balance(_context, false);
#endif

            if (steps == null) Finish("unknown scenario " + _scenario);
            else StartCoroutine(Run(steps));
        }

        private void Update()
        {
            // A step that never completes (a dialog, a failed load) must not leave the game running.
            if (!_finished && _scenario != null && Time.realtimeSinceStartup > _deadline) Finish("timed out");
        }

        /// <summary>Runs nested steps one frame at a time, so an exception ends the run with its message.</summary>
        private IEnumerator Run(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0 && !_finished)
            {
                object current = null;
                try
                {
                    var top = stack.Peek();
                    if (!top.MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }
                    current = top.Current;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Finish($"exception in step '{_context.Step}': {e.Message}");
                    yield break;
                }

                if (current is IEnumerator nested) stack.Push(nested);
                else yield return current;
            }
            Finish(_context.Failures == 0 ? null : _context.Failures + " check(s) failed");
        }

        private void Finish(string failure)
        {
            if (_finished) return;
            _finished = true;
            var result = failure == null ? "PASS" : "FAIL: " + failure;
            TestContext.Info("Result: " + result);
            _context?.WriteResult(result);
            // The manual setup leaves the game running for the person testing, unless the setup itself failed.
            if (failure != null || _scenario != "window-manual") Application.Quit();
        }

        private static string Argument(string prefix)
        {
            foreach (var argument in Environment.GetCommandLineArgs())
            {
                if (argument.StartsWith(prefix, StringComparison.Ordinal)) return argument.Substring(prefix.Length);
            }
            return null;
        }
    }
}
