using System;
using System.Collections;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Skywatch.TestDriver
{
    /// <summary>
    /// Real left clicks through Windows, for what only a real click proves. A button is pressed only while the
    /// foreground window belongs to this game process and the game reports the cursor where it was asked to be, so
    /// nothing is ever clicked in another program. Points are game pixels from the top-left corner.
    /// </summary>
    internal static class RealMouse
    {
        private const uint LeftDown = 0x0002;
        private const uint LeftUp = 0x0004;
        private const float Tolerance = 3f;

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

        /// <summary>Why the last move or click was not made, or null.</summary>
        public static string Problem { get; private set; }

        private static bool GameIsForeground(out IntPtr window)
        {
            window = GetForegroundWindow();
            GetWindowThreadProcessId(window, out var owner);
            return window != IntPtr.Zero && owner == (uint)Process.GetCurrentProcess().Id;
        }

        public static IEnumerator Focus()
        {
            if (!GameIsForeground(out _))
            {
                SetForegroundWindow(Process.GetCurrentProcess().MainWindowHandle);
                yield return new WaitForSecondsRealtime(1f);
            }
            Problem = GameIsForeground(out _) ? null : "the game window is not in the foreground";
        }

        public static IEnumerator MoveTo(Vector2 target)
        {
            Problem = null;
            if (!GameIsForeground(out var window))
            {
                Problem = "the game window is not in the foreground";
                yield break;
            }
            var origin = new Point();
            ClientToScreen(window, ref origin);
            var asked = new Vector2(origin.X + target.x, origin.Y + target.y);
            // Two tries: the second corrects for display scaling between Windows and the game.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                SetCursorPos(Mathf.RoundToInt(asked.x), Mathf.RoundToInt(asked.y));
                yield return new WaitForSecondsRealtime(0.25f);
                var at = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (Vector2.Distance(at, target) <= Tolerance) yield break;
                asked += target - at;
            }
            Problem = $"the cursor could not be put at {target} (game reads {Input.mousePosition})";
        }

        private static bool Press(uint button)
        {
            if (!GameIsForeground(out _))
            {
                Problem = "the game window is not in the foreground";
                return false;
            }
            mouse_event(button, 0, 0, 0, UIntPtr.Zero);
            return true;
        }

        public static IEnumerator Click(Vector2 target)
        {
            yield return MoveTo(target);
            if (Problem != null) yield break;
            // A moment of hover, as a person's click has: the game finds what is under the cursor each frame.
            yield return new WaitForSecondsRealtime(0.4f);
            if (!Press(LeftDown)) yield break;
            yield return new WaitForSecondsRealtime(0.1f);
            mouse_event(LeftUp, 0, 0, 0, UIntPtr.Zero);
            yield return new WaitForSecondsRealtime(1.2f);
        }

        public static IEnumerator Drag(Vector2 from, Vector2 to)
        {
            yield return MoveTo(from);
            if (Problem != null) yield break;
            if (!Press(LeftDown)) yield break;
            yield return new WaitForSecondsRealtime(0.2f);
            for (var step = 1; step <= 5; step++)
            {
                yield return MoveTo(Vector2.Lerp(from, to, step / 5f));
                if (Problem != null) break;
            }
            mouse_event(LeftUp, 0, 0, 0, UIntPtr.Zero);
            yield return new WaitForSecondsRealtime(1f);
        }
    }
}
