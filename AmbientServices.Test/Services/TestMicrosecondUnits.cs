using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Diagnostics;
using System.Threading;

namespace AmbientServices.Test;

/// <summary>
/// Pins the unit of every API that exposes a count of time: microseconds (1,000,000 a second) on every platform, never <see cref="Stopwatch.Frequency"/> ticks (10^7 a second on Windows, 10^9 on Linux and macOS) and never <see cref="TimeSpan"/> ticks (10^7 a second).
/// The expected values are literals, so these fail on any platform if a platform tick or a <see cref="TimeSpan"/> tick leaks back out.
/// </summary>
[TestClass]
public class TestMicrosecondUnits
{
    private static readonly AmbientService<IAmbientClock> _Clock = Ambient.GetService<IAmbientClock>();
    private static readonly AmbientService<IAmbientServiceProfiler> _ServiceProfiler = Ambient.GetService<IAmbientServiceProfiler>();

    [TestMethod]
    public void AmbientClockCountsMicroseconds()
    {
        using (AmbientClock.Pause())
        {
            long start = AmbientClock.Microseconds;
            TimeSpan startElapsed = AmbientClock.Elapsed;
            DateTime startUtc = AmbientClock.UtcNow;
            AmbientClock.SkipAhead(TimeSpan.FromSeconds(2));
            Assert.AreEqual(2_000_000, AmbientClock.Microseconds - start);
            AmbientClock.SkipAhead(500_000L);    // SkipAhead(long) takes microseconds: half a second
            Assert.AreEqual(2_500_000, AmbientClock.Microseconds - start);
            Assert.AreEqual(TimeSpan.FromSeconds(2.5), AmbientClock.Elapsed - startElapsed);
            Assert.AreEqual(TimeSpan.FromSeconds(2.5), AmbientClock.UtcNow - startUtc);
            Assert.AreEqual(AmbientClock.Microseconds, _Clock.Local?.Microseconds);
        }
    }
    [TestMethod]
    public void SkipAheadFloorsATimeSpanToTheMicrosecond()
    {
        using (AmbientClock.Pause())
        {
            long start = AmbientClock.Microseconds;
            AmbientClock.SkipAhead(TimeSpan.FromTicks(19));     // 1.9 microseconds
            Assert.AreEqual(1, AmbientClock.Microseconds - start);
        }
    }
    [TestMethod]
    public void SystemClockAdvancesAtOneMillionPerSecond()
    {
        // this deliberately measures the real (unpaused) clock against the framework stopwatch, whose Elapsed is a TimeSpan on every platform
        long before = AmbientClock.Microseconds;
        Stopwatch real = Stopwatch.StartNew();
        Thread.Sleep(50);   // the real clock is what is under test, so a paused clock can't stand in for it
        real.Stop();
        long after = AmbientClock.Microseconds;
        Assert.IsGreaterThanOrEqualTo(real.Elapsed.Ticks / 10 - 1, after - before);
        Assert.IsLessThan(real.Elapsed.Ticks / 10 + 1_000_000, after - before, "a TimeSpan tick would be 10 times too large, and a platform tick at 10^9 a second 1,000 times");
    }
    [TestMethod]
    public void AmbientStopwatchCountsMicroseconds()
    {
        Assert.AreEqual(1_000_000, AmbientStopwatch.Frequency);
        using (AmbientClock.Pause())
        {
            long timestamp = AmbientStopwatch.GetTimestamp();
            AmbientStopwatch stopwatch = new(true);
            AmbientClock.SkipAhead(TimeSpan.FromMilliseconds(1500));
            Assert.AreEqual(1_500_000, stopwatch.ElapsedMicroseconds);
            Assert.AreEqual(1.5, (double)stopwatch.ElapsedMicroseconds / AmbientStopwatch.Frequency);
            Assert.AreEqual(TimeSpan.FromMilliseconds(1500), stopwatch.Elapsed);
            Assert.AreEqual(1500, stopwatch.ElapsedMilliseconds);
            Assert.AreEqual(1_500_000, AmbientStopwatch.GetTimestamp() - timestamp);
        }
    }
    [TestMethod]
    public void TimeChangedNotificationsCarryMicroseconds()
    {
        using (AmbientClock.Pause())
        {
            IAmbientClock clock = _Clock.Local ?? throw new AssertFailedException("the paused clock is the local clock");
            RecordingSink sink = new();
            clock.RegisterTimeChangedNotificationSink(sink);
            try
            {
                AmbientClock.SkipAhead(TimeSpan.FromSeconds(1));
                Assert.AreEqual(1_000_000, sink.NewMicroseconds - sink.OldMicroseconds);
                Assert.AreEqual(sink.NewMicroseconds, clock.Microseconds);
            }
            finally
            {
                clock.DeregisterTimeChangedNotificationSink(sink);
            }
        }
    }
    private sealed class RecordingSink : IAmbientClockTimeChangedNotificationSink
    {
        public long OldMicroseconds { get; private set; }
        public long NewMicroseconds { get; private set; }
        public void TimeChanged(IAmbientClock clock, long oldMicroseconds, long newMicroseconds, DateTime oldUtcDateTime, DateTime newUtcDateTime)
        {
            OldMicroseconds = oldMicroseconds;
            NewMicroseconds = newMicroseconds;
        }
    }
    [TestMethod]
    public void ServiceProfilerCountsMicroseconds()
    {
        using (ScopedLocalServiceOverride<IAmbientServiceProfiler> o = new(new BasicAmbientServiceProfiler()))
        using (AmbientClock.Pause())
        using (AmbientServiceProfilerCoordinator coordinator = new())
        using (IAmbientServiceProfile scopeProfile = coordinator.CreateCallContextProfiler(nameof(ServiceProfilerCountsMicroseconds)))
        {
            _ServiceProfiler.Local?.SwitchSystem("X");
            AmbientClock.SkipAhead(TimeSpan.FromMilliseconds(80));
            _ServiceProfiler.Local?.SwitchSystem(null);
            bool found = false;
            foreach (AmbientServiceProfilerAccumulator stats in scopeProfile.ProfilerStatistics)
            {
                if (!string.Equals(stats.Group, "X", StringComparison.Ordinal)) continue;
                found = true;
                Assert.AreEqual(80_000, stats.TotalMicrosecondsUsed);
                Assert.AreEqual(80_000, stats.CriticalPathMicrosecondsUsed);
                Assert.AreEqual(TimeSpan.FromMilliseconds(80), stats.TimeUsed);
            }
            Assert.IsTrue(found);
        }
    }
    [TestMethod]
    public void BottleneckAccessCountsMicroseconds()
    {
        using (AmbientClock.Pause())
        {
            BasicAmbientBottleneckDetector detector = new();
            AmbientBottleneck bottleneck = new(nameof(BottleneckAccessCountsMicroseconds), AmbientBottleneckUtilizationAlgorithm.Linear, true, nameof(BottleneckAccessCountsMicroseconds), 1_000_000, TimeSpan.FromSeconds(1));
            AmbientBottleneckAccessor access = new(detector, bottleneck, AmbientClock.Microseconds);
            AmbientClock.SkipAhead(TimeSpan.FromMilliseconds(300));
            access.Dispose();
            Assert.AreEqual(300_000, access.AccessDurationMicroseconds);
            Assert.AreEqual(300_000, access.LimitUsed);
            Assert.AreEqual(1.0, access.Utilization, 1e-12);    // used for all 300 ms of a one-second-per-second limit; the ratio is the same on every platform
        }
    }
}
