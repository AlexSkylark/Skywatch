using System;

namespace Skywatch.Core.Presentation
{
    /// <summary>A duration as whole days and the hours left over, on the game's calendar.</summary>
    public readonly struct DaysAndHours
    {
        public DaysAndHours(long days, long hours)
        {
            Days = days;
            Hours = hours;
        }

        public long Days { get; }
        public long Hours { get; }
    }

    /// <summary>How a duration is cut into days and hours; the layer words the result in the player's language.</summary>
    public static class DurationSplit
    {
        /// <summary>
        /// Rounds to whole hours, then groups them into days. <paramref name="dayLength"/> and <paramref name="hourLength"/>
        /// are the calendar's, in seconds (a day of 6 hours on the stock Kerbin calendar).
        /// </summary>
        public static DaysAndHours Split(double seconds, double dayLength, double hourLength)
        {
            var hour = Math.Max(1, hourLength);
            var hours = (long)Math.Round(Math.Max(0, seconds) / hour);
            var perDay = Math.Max(1L, (long)Math.Round(Math.Max(1, dayLength) / hour));
            var days = hours / perDay;
            return new DaysAndHours(days, hours - days * perDay);
        }

        /// <summary>Whole game days, at least 1.</summary>
        public static int WholeDays(double seconds, double dayLength) =>
            (int)Math.Max(1, Math.Round(seconds / Math.Max(1, dayLength)));
    }
}
