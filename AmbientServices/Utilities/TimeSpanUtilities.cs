using System;
using System.Diagnostics;
using System.Threading;

namespace AmbientServices.Utilities;

/// <summary>
/// A static class that contains utility functions for <see cref="System.TimeSpan"/>.
/// </summary>
/// <remarks>
/// <pitch>The one place the platform's <see cref="Stopwatch"/> tick rate is seen: the system high-resolution timestamp is converted here, at the boundary, into microseconds, the unit every ambient clock, stopwatch, profiler, bottleneck and time-valued statistic API exposes on every platform, and timestamps in that unit are related to UTC <see cref="DateTime"/> ticks.</pitch>
/// <pledge><see cref="SystemMicroseconds"/> is <see cref="Stopwatch.GetTimestamp"/> converted to microseconds exactly (rounded toward negative infinity), with no overflow for any timestamp whose converted value fits in a <see cref="long"/>, and no drift: it is a pure function of the raw timestamp, never an accumulation, so it is monotonic whenever the raw timestamp is.  Timestamp-to-DateTime conversions are anchored to a baseline pair captured once at type initialization, so they are internally consistent and immune to later wall-clock adjustments, but they extrapolate from that baseline rather than re-reading the system clock; a microsecond timestamp converts to <see cref="DateTime"/> ticks exactly (ten per microsecond), and <see cref="DateTime"/> ticks convert back floored to the microsecond.  <see cref="MicrosecondsToTimeSpan"/> is exact; <see cref="TimeSpanToMicroseconds"/> floors to the microsecond.  The stopwatch-tick duration conversions are exact whenever the integer math fits in a <see cref="long"/> and lose at most double-precision rounding otherwise.</pledge>
/// <plan>The static initializer reduces the microsecond, <see cref="TimeSpan"/> and <see cref="Stopwatch.Frequency"/> rates by their GCDs to get the smallest multiplier/divisor pairs, precomputes double ratios as the fallback for the duration conversions, and captures a (timestamp, <see cref="DateTime.UtcNow"/>) baseline behind a memory barrier.  <see cref="FlooredScale"/> splits a value into whole divisors and a remainder before multiplying, so only the remainder (less than the divisor) is ever multiplied, which is what keeps it exact without <c>Int128</c> (unavailable on .NET Standard 2.0).</plan>
/// </remarks>
internal static class TimeSpanUtilities
{
    internal static readonly long TimeSpanToStopwatchMultiplier;
    internal static readonly long TimeSpanToStopwatchDivisor;
    private static readonly double TimeSpanToStopwatchRatio;
    internal static readonly long StopwatchToTimeSpanMultiplier;
    internal static readonly long StopwatchToTimeSpanDivisor;
    private static readonly double StopwatchToTimeSpanRatio;
    internal static readonly long StopwatchToMicrosecondsMultiplier;
    internal static readonly long StopwatchToMicrosecondsDivisor;
    private static readonly long BaselineMicroseconds;
    private static readonly long BaselineDateTimeTicks;
#pragma warning disable CA1810  // it should be faster in this case to do it this way because the values depend on each other
    static TimeSpanUtilities()
#pragma warning restore CA1810
    {
        ulong timeSpanTicksPerSecond = TimeSpan.TicksPerSecond;
        ulong stopwatchTicksPerSecond = (ulong)Stopwatch.Frequency;
        // adjust the multipliers and divisors to reduce the range of values that will cause overflow during conversion by removing all common divisors
        ulong gcd = GCD(timeSpanTicksPerSecond, stopwatchTicksPerSecond);
        TimeSpanToStopwatchMultiplier = (long)(stopwatchTicksPerSecond / gcd);
        TimeSpanToStopwatchDivisor = (long)(timeSpanTicksPerSecond / gcd);
        TimeSpanToStopwatchRatio = TimeSpanToStopwatchMultiplier / (double)TimeSpanToStopwatchDivisor;
        StopwatchToTimeSpanMultiplier = (long)(timeSpanTicksPerSecond / gcd);
        StopwatchToTimeSpanDivisor = (long)(stopwatchTicksPerSecond / gcd);
        StopwatchToTimeSpanRatio = StopwatchToTimeSpanMultiplier / (double)StopwatchToTimeSpanDivisor;
        ulong microsecondGcd = GCD(MicrosecondsPerSecond, stopwatchTicksPerSecond);
        StopwatchToMicrosecondsMultiplier = (long)(MicrosecondsPerSecond / microsecondGcd);
        StopwatchToMicrosecondsDivisor = (long)(stopwatchTicksPerSecond / microsecondGcd);
        BaselineMicroseconds = SystemMicroseconds();     // note that it doesn't matter if AmbientClock is in use--these are *relative* numbers, so the conversion should work either way
#if DEBUG   // delay this a little bit just in case it makes a difference
        System.Threading.Thread.Sleep(73);
#endif
        // we can't use AmbientClock here because it probably hasn't been fully initialized yet
        BaselineDateTimeTicks = DateTime.UtcNow.Ticks;
        // make sure that nobody else gets times before these
        System.Threading.Thread.MemoryBarrier();
        TimeSpanStopwatchConversionLeastCommonMultiple = TimeSpanToStopwatchMultiplier * TimeSpanToStopwatchDivisor;
    }
    internal static ulong GCD(ulong a, ulong b)
    {
        while (a != 0 && b != 0)
        {
            if (a > b) a %= b; else b %= a;
        }
        return a | b;
    }
    /// <summary>
    /// Gets the smallest number of ticks than can be successfully roundtripped between stopwatch ticks and timespan ticks without any loss of accuracy.
    /// </summary>
    internal static long TimeSpanStopwatchConversionLeastCommonMultiple { get; private set; }
    /// <summary>
    /// Converts <see cref="TimeSpan"/> ticks to <see cref="System.Diagnostics.Stopwatch"/> ticks as accurately as possible using integer conversion if possible without overflow, or <see cref="double"/> multiplication if not.
    /// </summary>
    /// <param name="timeSpanTicks">The number of <see cref="TimeSpan"/> ticks.</param>
    /// <returns>The equivalent number of <see cref="System.Diagnostics.Stopwatch"/> ticks</returns>
    public static long TimeSpanTicksToStopwatchTicks(long timeSpanTicks)
    {
        try
        {
            checked
            {
                return timeSpanTicks * TimeSpanToStopwatchMultiplier / TimeSpanToStopwatchDivisor;
            }
        }
        // Coverage note: the testability of this code depends on the values of system constants which cannot be altered by the test code
        catch (OverflowException)
        {
            return (long)(timeSpanTicks * TimeSpanToStopwatchRatio);
        }
    }
    /// <summary>
    /// Converts <see cref="System.Diagnostics.Stopwatch"/> ticks to <see cref="TimeSpan"/> ticks as accurately as possible using integer conversion if possible without overflow, or <see cref="double"/> multiplication if not.
    /// </summary>
    /// <param name="timeSpanTicks">The number of <see cref="System.Diagnostics.Stopwatch"/> ticks.</param>
    /// <returns>The equivalent number of <see cref="TimeSpan"/> ticks</returns>
    public static long StopwatchTicksToTimeSpanTicks(long timeSpanTicks)
    {
        try
        {
            checked
            {
                return timeSpanTicks * StopwatchToTimeSpanMultiplier / StopwatchToTimeSpanDivisor;
            }
        }
        // Coverage note: the testability of this code depends on the values of system constants which cannot be altered by the test code
        catch (OverflowException)
        {
            return (long)(timeSpanTicks * StopwatchToTimeSpanRatio);
        }
    }
    /// <summary>
    /// The number of microseconds in a second: the <see cref="AmbientStopwatch.Frequency"/> of every ambient clock, stopwatch and time-valued statistic on every platform.
    /// </summary>
    internal const long MicrosecondsPerSecond = 1_000_000;
    /// <summary>
    /// The number of <see cref="TimeSpan"/> (and <see cref="DateTime"/>) ticks in a microsecond.
    /// </summary>
    internal const long TimeSpanTicksPerMicrosecond = TimeSpan.TicksPerMillisecond / 1000;
    /// <summary>
    /// Gets the system high-resolution timestamp (<see cref="Stopwatch.GetTimestamp"/>) in microseconds, the unit of <see cref="AmbientClock.Microseconds"/> on every platform.
    /// </summary>
    /// <returns>The current system timestamp, in microseconds.</returns>
    public static long SystemMicroseconds()
    {
        return FlooredScale(Stopwatch.GetTimestamp(), StopwatchToMicrosecondsMultiplier, StopwatchToMicrosecondsDivisor);
    }
    /// <summary>
    /// Converts a number of microseconds to the <see cref="TimeSpan"/> it spans, exactly.
    /// </summary>
    /// <param name="microseconds">The number of microseconds.</param>
    /// <returns>The equivalent <see cref="TimeSpan"/>.</returns>
    public static TimeSpan MicrosecondsToTimeSpan(long microseconds)
    {
        return new TimeSpan(microseconds * TimeSpanTicksPerMicrosecond);
    }
    /// <summary>
    /// Converts a <see cref="TimeSpan"/> to whole microseconds, rounding toward negative infinity.
    /// </summary>
    /// <param name="timeSpan">The <see cref="TimeSpan"/>.</param>
    /// <returns>The number of whole microseconds in <paramref name="timeSpan"/>.</returns>
    public static long TimeSpanToMicroseconds(TimeSpan timeSpan)
    {
        return FlooredScale(timeSpan.Ticks, 1, TimeSpanTicksPerMicrosecond);
    }
    /// <summary>
    /// Converts a timestamp in microseconds (from <see cref="SystemMicroseconds"/> or <see cref="AmbientClock.Microseconds"/>) to UTC <see cref="DateTime"/> ticks.
    /// </summary>
    /// <param name="timestamp">A timestamp in microseconds.</param>
    /// <returns>The number of UTC <see cref="DateTime "/>ticks.</returns>
    public static long TimestampToDateTime(long timestamp)
    {
        return BaselineDateTimeTicks + (timestamp - BaselineMicroseconds) * TimeSpanTicksPerMicrosecond;
    }
    /// <summary>
    /// Converts UTC <see cref="DateTime"/> ticks to a timestamp in microseconds, rounding toward negative infinity.
    /// </summary>
    /// <param name="dateTimeTicks">Ticks from a UTC <see cref="DateTime"/>.</param>
    /// <returns>The corresponding timestamp, in microseconds.</returns>
    public static long DateTimeToTimestamp(long dateTimeTicks)
    {
        return BaselineMicroseconds + FlooredScale(dateTimeTicks - BaselineDateTimeTicks, 1, TimeSpanTicksPerMicrosecond);
    }
    /// <summary>
    /// Computes <paramref name="value"/> * <paramref name="multiplier"/> / <paramref name="divisor"/> exactly, rounding toward negative infinity.
    /// </summary>
    /// <remarks>
    /// FLOORED, NOT TRUNCATED, so the distance between two converted timestamps depends only on the distance between the originals, never on their sign.
    /// The value is split into whole divisors and a remainder in [0, divisor) before multiplying, so only the remainder is multiplied by the multiplier: the
    /// result is exact, with no intermediate overflow as long as the result fits and multiplier * divisor fits (the GCD-reduced rates always do), and no drift.
    /// </remarks>
    /// <param name="value">The value to scale.</param>
    /// <param name="multiplier">The multiplier, positive.</param>
    /// <param name="divisor">The divisor, positive.</param>
    /// <returns>The floor of the exact scaled value.</returns>
    internal static long FlooredScale(long value, long multiplier, long divisor)
    {
        long quotient = Math.DivRem(value, divisor, out long remainder);
        if (remainder < 0)
        {
            quotient -= 1;
            remainder += divisor;
        }
        return quotient * multiplier + remainder * multiplier / divisor;
    }
}
