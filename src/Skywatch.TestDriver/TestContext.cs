using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>What every scenario needs: checks, screenshots and the result file.</summary>
    internal sealed class TestContext
    {
        private readonly string _outputDirectory;
        private readonly List<string> _lines = new List<string>();
        private int _screenshots;

        public TestContext(string outputDirectory)
        {
            _outputDirectory = outputDirectory;
        }

        public string OutputDirectory => _outputDirectory;

        public string Step { get; private set; } = "start";
        public int Failures { get; private set; }

        public void Begin(string step)
        {
            Step = step;
            _lines.Add("== " + step);
            Info("Step: " + step);
        }

        public bool Check(bool passed, string what)
        {
            if (!passed) Failures++;
            var line = (passed ? "ok    " : "FAIL  ") + what;
            _lines.Add(line);
            Info(line);
            return passed;
        }

        /// <summary>A value worth reading in the result file, not a check.</summary>
        public void Note(string text)
        {
            _lines.Add("      " + text);
            Info(text);
        }

        public IEnumerator Screenshot(string name)
        {
            var path = Path.Combine(_outputDirectory, $"{++_screenshots:00}-{name}.png");
            Debug.developerConsoleVisible = false; // the development build's console covers part of the screen
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            var until = Time.realtimeSinceStartup + 10f;
            while (!File.Exists(path) && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            if (!File.Exists(path)) Check(false, "screenshot " + name + " written");
        }

        public void WriteResult(string result)
        {
            try
            {
                var text = new List<string> { result };
                text.AddRange(_lines);
                File.WriteAllLines(Path.Combine(_outputDirectory, "result.txt"), text.ToArray());
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public static void Info(string message) => Debug.Log("[AutoTest] " + message);
    }
}
