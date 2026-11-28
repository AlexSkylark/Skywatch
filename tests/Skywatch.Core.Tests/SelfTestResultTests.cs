#if DEBUG
using System;
using System.Collections.Generic;
using Skywatch.Core.Diagnostics;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class SelfTestResultTests
    {
        [Fact]
        public void Pass_line_has_exact_format()
        {
            Assert.Equal("[SELFTEST] PASS ledger-covers-all-bodies",
                SelfTestResult.Pass("ledger-covers-all-bodies").ToLogLine());
        }

        [Fact]
        public void Fail_line_has_exact_format()
        {
            var result = SelfTestResult.Fail("unknown-bodies-hidden", "orbit drawn for Duna");
            Assert.False(result.Passed);
            Assert.Equal("[SELFTEST] FAIL unknown-bodies-hidden: orbit drawn for Duna", result.ToLogLine());
        }

        [Fact]
        public void FailIfAny_lists_every_offender()
        {
            var result = SelfTestResult.FailIfAny("ledger-covers-all-bodies", "not in ledger",
                new List<string> { "Duna", "Gael", "Iota" });
            Assert.Equal("[SELFTEST] FAIL ledger-covers-all-bodies: not in ledger: Duna, Gael, Iota", result.ToLogLine());
        }

        [Fact]
        public void FailIfAny_passes_when_there_are_no_offenders()
        {
            Assert.True(SelfTestResult.FailIfAny("x", "problem", new List<string>()).Passed);
            Assert.True(SelfTestResult.FailIfAny("x", "problem", null).Passed);
        }

        [Fact]
        public void Exception_becomes_a_fail_on_one_line()
        {
            var result = SelfTestResult.FromException("characterized-full", new InvalidOperationException("bad\r\nthing\nhere"));
            Assert.Equal("[SELFTEST] FAIL characterized-full: exception bad thing here", result.ToLogLine());
        }

        [Fact]
        public void Empty_detail_still_produces_a_readable_fail()
        {
            Assert.Equal("[SELFTEST] FAIL a: no detail", SelfTestResult.Fail("a", "").ToLogLine());
        }

        [Theory]
        [InlineData("ledger-covers-all-bodies")]
        [InlineData("a")]
        [InlineData("check-2")]
        public void Kebab_case_ids_are_valid(string id)
        {
            Assert.True(SelfTestResult.IsValidCheckId(id));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Ledger-Covers")]
        [InlineData("ledger_covers")]
        [InlineData("ledger covers")]
        [InlineData("-ledger")]
        [InlineData("ledger-")]
        [InlineData("ledger--covers")]
        public void Other_ids_are_rejected(string id)
        {
            Assert.False(SelfTestResult.IsValidCheckId(id));
            Assert.Throws<ArgumentException>(() => SelfTestResult.Pass(id));
        }
    }
}
#endif
