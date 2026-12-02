using Skywatch.Core.Presentation;
using Xunit;

namespace Skywatch.Core.Tests
{
    public class DurationSplitTests
    {
        private const double Day = 21600; // 6-hour days
        private const double Hour = 3600;

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(-5, 0, 0)]
        [InlineData(1000, 0, 0)]      // under half an hour rounds down
        [InlineData(1900, 0, 1)]      // over half an hour rounds up
        [InlineData(3 * 3600, 0, 3)]
        [InlineData(21600, 1, 0)]     // exact day
        [InlineData(21600 + 4 * 3600, 1, 4)]
        [InlineData(2 * 21600 + 3600, 2, 1)]
        public void Splits_into_days_and_hours_on_the_stock_calendar(double seconds, long days, long hours)
        {
            var split = DurationSplit.Split(seconds, Day, Hour);
            Assert.Equal(days, split.Days);
            Assert.Equal(hours, split.Hours);
        }

        [Fact]
        public void Follows_a_calendar_that_is_not_the_stock_one()
        {
            var split = DurationSplit.Split(24 * 3600 + 5 * 3600, 24 * 3600, 3600);
            Assert.Equal(1, split.Days);
            Assert.Equal(5, split.Hours);
        }

        [Fact]
        public void A_degenerate_calendar_does_not_divide_by_zero()
        {
            var split = DurationSplit.Split(10, 0, 0);
            Assert.Equal(10, split.Days + split.Hours);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(100, 1)]
        [InlineData(21600, 1)]
        [InlineData(1.4 * 21600, 1)]
        [InlineData(1.5 * 21600, 2)]
        [InlineData(10 * 21600, 10)]
        public void Whole_days_are_at_least_one(double seconds, int days)
        {
            Assert.Equal(days, DurationSplit.WholeDays(seconds, Day));
        }

        [Fact]
        public void Whole_days_follow_the_calendars_day_length()
        {
            Assert.Equal(3, DurationSplit.WholeDays(3 * 86400, 86400));
        }
    }
}
