using AmbientServices.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Diagnostics;
using System.Text;

namespace AmbientServices.Test;

[TestClass]
public class TestTimeSpanUtilities
{
    [TestMethod]
    public void GCD()
    {
        Assert.AreEqual(1UL, TimeSpanUtilities.GCD(53, 7));
        Assert.AreEqual(5UL, TimeSpanUtilities.GCD(60, 5));
        Assert.AreEqual(5UL, TimeSpanUtilities.GCD(35, 15));
    }
    /// <summary>
    /// Performs tests on <see cref="TimeSpanUtilities"/>.
    /// </summary>
    [TestMethod]
    public void TimeSpanTicksToStopwatchTicks()
    {
        foreach (long millisecondsToSleep in new long[] { 100, 1000, 10000, 100000 })
        {
            StringBuilder s = new();
            s.AppendLine($"millisecondsToSleep = {millisecondsToSleep}");
            s.AppendLine($"Stopwatch.Frequency = {Stopwatch.Frequency}");
            s.AppendLine($"TimeSpan.TicksPerSecond = {TimeSpan.TicksPerSecond}");
            s.AppendLine($"TimeSpanExtensions.TimeSpanToStopwatchMultiplier = {TimeSpanUtilities.TimeSpanToStopwatchMultiplier}");
            s.AppendLine($"TimeSpanExtensions.TimeSpanToStopwatchDivisor = {TimeSpanUtilities.TimeSpanToStopwatchDivisor}");
            s.AppendLine($"TimeSpan.FromMilliseconds(millisecondsToSleep).Ticks = {TimeSpan.FromMilliseconds(millisecondsToSleep).Ticks}");
            s.AppendLine($"TimeSpanExtensions.TimeSpanTicksToStopwatchTicks(TimeSpan.FromMilliseconds(millisecondsToSleep).Ticks) = {TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpan.FromMilliseconds(millisecondsToSleep).Ticks)}");
            Assert.AreEqual(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpan.FromMilliseconds(millisecondsToSleep).Ticks), millisecondsToSleep * Stopwatch.Frequency / 1000, s.ToString());
        }
    }
    /// <summary>
    /// Performs tests on <see cref="TimeSpanUtilities"/>.
    /// </summary>
    [TestMethod]
    public void TimeSpanTicksAndStopwatchOverflowHandling()
    {
        TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(long.MaxValue);
        TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(long.MaxValue);
    }
    [TestMethod]
    public void TimeSpanStopwatchTicksRoundTrip()
    {
        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 1, TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 1)));
        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100, TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100)));
        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100000, TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100000)));
        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 10000000000, TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 10000000000)));

        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 1, TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 1)));
        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100, TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100)));
        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100000, TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 100000)));
        Assert.AreEqual(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 10000000000, TimeSpanUtilities.StopwatchTicksToTimeSpanTicks(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(TimeSpanUtilities.TimeSpanStopwatchConversionLeastCommonMultiple * 10000000000)));
    }
    [TestMethod]
    public void TimeSpanDateTimeTimestampRoundTrip()
    {
        foreach (long offset in new long[] { 0, 1, 100, 100000, 10000000000, 100000000000000 })
        {
            Assert.AreEqual(offset, TimeSpanUtilities.DateTimeToTimestamp(TimeSpanUtilities.TimestampToDateTime(offset)));
            Assert.AreEqual(-offset, TimeSpanUtilities.DateTimeToTimestamp(TimeSpanUtilities.TimestampToDateTime(-offset)));
        }

        long baseTicks = DateTime.UtcNow.Ticks;

        foreach (long offset in new long[] { 0, 1, 100, 100000, 10000000000, 100000000000000 })
        {
            // DateTime ticks convert to whole microseconds (floored), so only whole microseconds survive the round trip
            long dateTimeTicks = baseTicks + offset;
            long flooredToMicrosecond = TimeSpanUtilities.TimestampToDateTime(TimeSpanUtilities.DateTimeToTimestamp(dateTimeTicks));
            Assert.IsLessThanOrEqualTo(dateTimeTicks, flooredToMicrosecond);
            Assert.IsGreaterThan(dateTimeTicks - 10, flooredToMicrosecond);
            Assert.AreEqual(flooredToMicrosecond, TimeSpanUtilities.TimestampToDateTime(TimeSpanUtilities.DateTimeToTimestamp(flooredToMicrosecond)));
        }
    }
    /// <summary>
    /// Five seconds between two timestamps is five seconds between the converted times on EITHER side of the baseline: a clock started before the baseline
    /// (a paused clock created before <see cref="TimeSpanUtilities"/> was first used) once measured 4.9999999 s wherever the conversion divided (Linux's 1 GHz stopwatch).
    /// Timestamps are microseconds now, so the conversions are exact multiples, but the property still holds and is still pinned.
    /// </summary>
    [TestMethod]
    public void TimestampDistancesSurviveConversionOnEitherSideOfTheBaseline()
    {
        long fiveSeconds = 5_000_000;       // in microseconds
        long fiveSecondsTicks = TimeSpan.FromSeconds(5).Ticks;
        long now = TimeSpanUtilities.SystemMicroseconds();
        long beforeBaseline = now - 3_600_000_000;    // the baseline was captured when this process first used the type, well within the last hour
        for (long offset = 0; offset < 1000; ++offset)
        {
            foreach (long start in new[] { beforeBaseline - offset, now + offset })
            {
                long elapsed = TimeSpanUtilities.TimestampToDateTime(start + fiveSeconds) - TimeSpanUtilities.TimestampToDateTime(start);
                Assert.AreEqual(fiveSecondsTicks, elapsed, $"start={start}, now={now}, Stopwatch.Frequency={Stopwatch.Frequency}");
            }
        }
        long utcNow = DateTime.UtcNow.Ticks;
        long beforeBaselineTicks = utcNow - TimeSpan.FromHours(1).Ticks;
        for (long offset = 0; offset < 1000; ++offset)
        {
            foreach (long start in new[] { beforeBaselineTicks - offset, utcNow + offset })
            {
                long elapsed = TimeSpanUtilities.DateTimeToTimestamp(start + fiveSecondsTicks) - TimeSpanUtilities.DateTimeToTimestamp(start);
                Assert.AreEqual(fiveSeconds, elapsed, $"start={start}, utcNow={utcNow}, Stopwatch.Frequency={Stopwatch.Frequency}");
            }
        }
    }
    /// <summary>
    /// The system timestamp reaches callers in microseconds on every platform: it advances at 1,000,000 per second, whatever <see cref="Stopwatch.Frequency"/> is.
    /// </summary>
    [TestMethod]
    public void SystemMicrosecondsAreMicroseconds()
    {
        long rawBefore = Stopwatch.GetTimestamp();
        long before = TimeSpanUtilities.SystemMicroseconds();
        long after = TimeSpanUtilities.SystemMicroseconds();
        long rawAfter = Stopwatch.GetTimestamp();
        Assert.IsGreaterThanOrEqualTo(before, after);
        Assert.IsGreaterThanOrEqualTo(TimeSpanUtilities.FlooredScale(rawBefore, 1_000_000, Stopwatch.Frequency), before);
        Assert.IsLessThanOrEqualTo(TimeSpanUtilities.FlooredScale(rawAfter, 1_000_000, Stopwatch.Frequency), after);
    }
    /// <summary>
    /// The scaling is exact, floored, and does not overflow at long uptimes for any frequency, including ones that share few factors with 10^7 (the old 3,579,545 Hz ACPI timer) and the 1 GHz Linux and macOS stopwatch.
    /// </summary>
    [TestMethod]
    public void TimeSpanAndMicrosecondConversions()
    {
        Assert.AreEqual(TimeSpan.FromMilliseconds(1.5), TimeSpanUtilities.MicrosecondsToTimeSpan(1_500));
        Assert.AreEqual(1_500, TimeSpanUtilities.TimeSpanToMicroseconds(TimeSpan.FromMilliseconds(1.5)));
        Assert.AreEqual(1, TimeSpanUtilities.TimeSpanToMicroseconds(TimeSpan.FromTicks(19)));     // floored
        Assert.AreEqual(-2, TimeSpanUtilities.TimeSpanToMicroseconds(TimeSpan.FromTicks(-11)));   // floored, not truncated
    }
    [TestMethod]
    public void FlooredScaleIsExactWithoutOverflow()
    {
        foreach (long frequency in new long[] { 10_000_000, 1_000_000_000, 3_579_545, 2_400_000_000, 1 })
        {
            ulong gcd = TimeSpanUtilities.GCD(TimeSpan.TicksPerSecond, (ulong)frequency);
            long multiplier = TimeSpan.TicksPerSecond / (long)gcd;
            long divisor = frequency / (long)gcd;
            long hundredYears = frequency * 86400L * 36525L;   // a raw timestamp a century of uptime in, which a GHz-class stopwatch makes most of the range of a long
            foreach (long raw in new long[] { 0, 1, -1, divisor - 1, divisor, divisor + 1, -divisor - 1, 123_456_789_012, hundredYears, -hundredYears })
            {
                System.Numerics.BigInteger exact = System.Numerics.BigInteger.Multiply(raw, multiplier);
                System.Numerics.BigInteger quotient = System.Numerics.BigInteger.DivRem(exact, divisor, out System.Numerics.BigInteger remainder);
                if (remainder < 0) quotient -= 1;
                Assert.AreEqual((long)quotient, TimeSpanUtilities.FlooredScale(raw, multiplier, divisor), $"raw={raw}, frequency={frequency}");
            }
        }
    }
}
