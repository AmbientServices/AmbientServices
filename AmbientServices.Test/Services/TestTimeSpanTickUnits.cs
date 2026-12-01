using AmbientServices.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Diagnostics;
using System.Threading;

namespace AmbientServices.Test;

/// <summary>
/// Pins the unit of every API that exposes ticks: <see cref="TimeSpan"/> ticks (100 ns, 10,000,000 a second) on every platform, never <see cref="Stopwatch.Frequency"/> ticks (10^7 a second on Windows, 10^9 on Linux and macOS).
/// The expected values are literals, so these fail on any platform whose stopwatch runs at another rate if a platform tick leaks back out.
/// </summary>
[TestClass]
public class TestTimeSpanTickUnits
{
    private static readonly AmbientService<IAmbientClock> _Clock = Ambient.GetService<IAmbientClock>();
    private static readonly AmbientService<IAmbientServiceProfiler> _ServiceProfiler = Ambient.GetService<IAmbientServiceProfiler>();

    [TestMethod]
    public void AmbientClockTicksAreTimeSpanTicks()
    {
        using (AmbientClock.Pause())
        {
            long start = AmbientClock.Ticks;
            TimeSpan startElapsed = AmbientClock.Elapsed;
            DateTime startUtc = AmbientClock.UtcNow;
            AmbientClock.SkipAhead(TimeSpan.FromSeconds(2));
            Assert.AreEqual(20_000_000, AmbientClock.Ticks - start);
            AmbientClock.SkipAhead(5_000_000L);    // SkipAhead(long) takes TimeSpan ticks: half a second
            Assert.AreEqual(25_000_000, AmbientClock.Ticks - start);
            Assert.AreEqual(TimeSpan.FromSeconds(2.5), AmbientClock.Elapsed - startElapsed);
            Assert.AreEqual(TimeSpan.FromSeconds(2.5), AmbientClock.UtcNow - startUtc);
            Assert.AreEqual(AmbientClock.Ticks, _Clock.Local?.Ticks);
        }
    }
    [TestMethod]
    public void SystemClockTicksAdvanceAtTenMillionPerSecond()
    {
        // this deliberately measures the real (unpaused) clock against the framework stopwatch, whose Elapsed is a TimeSpan on every platform
        long before = AmbientClock.Ticks;
        Stopwatch real = Stopwatch.StartNew();
        Thread.Sleep(50);   // the real clock is what is under test, so a paused clock can't stand in for it
        real.Stop();
        long after = AmbientClock.Ticks;
        Assert.IsGreaterThanOrEqualTo(real.Elapsed.Ticks - 1, after - before);
        Assert.IsLessThan(real.Elapsed.Ticks + TimeSpan.TicksPerSecond, after - before, "a platform tick at 10^9 a second would be 100 times too large");
    }
    [TestMethod]
    public void AmbientStopwatchTicksAreTimeSpanTicks()
    {
        Assert.AreEqual(10_000_000, AmbientStopwatch.Frequency);
        using (AmbientClock.Pause())
        {
            long timestamp = AmbientStopwatch.GetTimestamp();
            AmbientStopwatch stopwatch = new(true);
            AmbientClock.SkipAhead(TimeSpan.FromMilliseconds(1500));
            Assert.AreEqual(15_000_000, stopwatch.ElapsedTicks);
            Assert.AreEqual(1.5, (double)stopwatch.ElapsedTicks / AmbientStopwatch.Frequency);
            Assert.AreEqual(TimeSpan.FromMilliseconds(1500), stopwatch.Elapsed);
            Assert.AreEqual(1500, stopwatch.ElapsedMilliseconds);
            Assert.AreEqual(15_000_000, AmbientStopwatch.GetTimestamp() - timestamp);
        }
    }
    [TestMethod]
    public void TimeChangedNotificationsCarryTimeSpanTicks()
    {
        using (AmbientClock.Pause())
        {
            IAmbientClock clock = _Clock.Local ?? throw new AssertFailedException("the paused clock is the local clock");
            RecordingSink sink = new();
            clock.RegisterTimeChangedNotificationSink(sink);
            try
            {
                AmbientClock.SkipAhead(TimeSpan.FromSeconds(1));
                Assert.AreEqual(10_000_000, sink.NewTicks - sink.OldTicks);
                Assert.AreEqual(sink.NewTicks, clock.Ticks);
            }
            finally
            {
                clock.DeregisterTimeChangedNotificationSink(sink);
            }
        }
    }
    private sealed class RecordingSink : IAmbientClockTimeChangedNotificationSink
    {
        public long OldTicks { get; private set; }
        public long NewTicks { get; private set; }
        public void TimeChanged(IAmbientClock clock, long oldTicks, long newTicks, DateTime oldUtcDateTime, DateTime newUtcDateTime)
        {
            OldTicks = oldTicks;
            NewTicks = newTicks;
        }
    }
    [TestMethod]
    public void ServiceProfilerTicksAreTimeSpanTicks()
    {
        using (ScopedLocalServiceOverride<IAmbientServiceProfiler> o = new(new BasicAmbientServiceProfiler()))
        using (AmbientClock.Pause())
        using (AmbientServiceProfilerCoordinator coordinator = new())
        using (IAmbientServiceProfile scopeProfile = coordinator.CreateCallContextProfiler(nameof(ServiceProfilerTicksAreTimeSpanTicks)))
        {
            _ServiceProfiler.Local?.SwitchSystem("X");
            AmbientClock.SkipAhead(TimeSpan.FromMilliseconds(80));
            _ServiceProfiler.Local?.SwitchSystem(null);
            bool found = false;
            foreach (AmbientServiceProfilerAccumulator stats in scopeProfile.ProfilerStatistics)
            {
                if (!string.Equals(stats.Group, "X", StringComparison.Ordinal)) continue;
                found = true;
                Assert.AreEqual(800_000, stats.TotalTicksUsed);
                Assert.AreEqual(800_000, stats.CriticalPathTicksUsed);
                Assert.AreEqual(TimeSpan.FromMilliseconds(80), stats.TimeUsed);
#pragma warning disable CS0618   // the obsolete forwarders keep their old platform-tick meaning for one release
                Assert.AreEqual(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(800_000), stats.TotalStopwatchTicksUsed);
                Assert.AreEqual(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(800_000), stats.CriticalPathStopwatchTicksUsed);
#pragma warning restore CS0618
            }
            Assert.IsTrue(found);
        }
    }
    [TestMethod]
    public void BottleneckAccessTicksAreTimeSpanTicks()
    {
        using (AmbientClock.Pause())
        {
            BasicAmbientBottleneckDetector detector = new();
            AmbientBottleneck bottleneck = new(nameof(BottleneckAccessTicksAreTimeSpanTicks), AmbientBottleneckUtilizationAlgorithm.Linear, true, nameof(BottleneckAccessTicksAreTimeSpanTicks), TimeSpan.FromSeconds(1).Ticks, TimeSpan.FromSeconds(1));
            AmbientBottleneckAccessor access = new(detector, bottleneck, AmbientClock.Ticks);
            AmbientClock.SkipAhead(TimeSpan.FromMilliseconds(300));
            access.Dispose();
            Assert.AreEqual(3_000_000, access.AccessDurationTicks);
            Assert.AreEqual(3_000_000, access.LimitUsed);
#pragma warning disable CS0618   // the obsolete forwarder keeps its old platform-tick meaning for one release
            Assert.AreEqual(TimeSpanUtilities.TimeSpanTicksToStopwatchTicks(3_000_000), access.AccessDurationStopwatchTicks);
#pragma warning restore CS0618
            Assert.AreEqual(1.0, access.Utilization, 1e-12);    // used for all 300 ms of a one-second-per-second limit; the ratio is the same on every platform
        }
    }
}
