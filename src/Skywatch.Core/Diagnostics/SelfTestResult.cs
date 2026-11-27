#if DEBUG
using System;
using System.Collections.Generic;

namespace Skywatch.Core.Diagnostics
{
    /// <summary>
    /// Outcome of one in-game self-test (Debug builds only). <see cref="ToLogLine"/> produces the exact
    /// text parsed by tools/lastlog.sh; the KSP layer adds the "[Skywatch] " prefix through its Log class.
    /// See docs/specs/v0.01-debug-selftests.md.
    /// </summary>
    public sealed class SelfTestResult
    {
        public const string Tag = "[SELFTEST]";

        private SelfTestResult(string checkId, bool passed, string detail)
        {
            if (!IsValidCheckId(checkId))
                throw new ArgumentException($"Self-test id '{checkId}' is not kebab-case.", nameof(checkId));
            CheckId = checkId;
            Passed = passed;
            Detail = detail;
        }

        public string CheckId { get; }
        public bool Passed { get; }

        /// <summary>Why the check failed, on a single line; null for a pass.</summary>
        public string Detail { get; }

        public static SelfTestResult Pass(string checkId) => new SelfTestResult(checkId, true, null);

        public static SelfTestResult Fail(string checkId, string detail) =>
            new SelfTestResult(checkId, false, OneLine(string.IsNullOrEmpty(detail) ? "no detail" : detail));

        /// <summary>
        /// Fails with "problem: A, B, C", listing every offending body. Passes if the list is empty,
        /// so a check can hand over its findings without branching.
        /// </summary>
        public static SelfTestResult FailIfAny(string checkId, string problem, ICollection<string> offenders)
        {
            if (offenders == null || offenders.Count == 0) return Pass(checkId);
            return Fail(checkId, problem + ": " + string.Join(", ", offenders));
        }

        public static SelfTestResult FromException(string checkId, Exception e) =>
            Fail(checkId, "exception " + (e == null ? "(null)" : e.Message));

        /// <summary>"[SELFTEST] PASS id" or "[SELFTEST] FAIL id: detail".</summary>
        public string ToLogLine() =>
            Passed ? $"{Tag} PASS {CheckId}" : $"{Tag} FAIL {CheckId}: {Detail}";

        public override string ToString() => ToLogLine();

        /// <summary>Lowercase letters and digits in groups separated by single hyphens, e.g. "unknown-bodies-hidden".</summary>
        public static bool IsValidCheckId(string id)
        {
            if (string.IsNullOrEmpty(id) || id[0] == '-' || id[id.Length - 1] == '-') return false;
            for (var i = 0; i < id.Length; i++)
            {
                var c = id[i];
                if (c == '-')
                {
                    if (id[i - 1] == '-') return false;
                    continue;
                }
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))) return false;
            }
            return true;
        }

        private static string OneLine(string text) =>
            text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
    }
}
#endif
