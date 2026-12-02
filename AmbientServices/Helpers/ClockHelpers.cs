using AmbientServices.Utilities;
using System;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;

namespace AmbientServices;

/// <summary>
/// A static class that utilizes the ambient <see cref="IAmbientClock"/> service if there is one, or the system clock if not.
/// </summary>
/// <remarks>
/// <pitch>
/// The way code in this library and its consumers should read time: <see cref="UtcNow"/>, <see cref="Now"/>, <see cref="Microseconds"/>, and <see cref="Elapsed"/> observe the ambient <see cref="IAmbientClock"/> when one is registered and fall back to the system clock (at essentially zero overhead) when none is.  Test code uses <see cref="Pause"/> and the skip/sleep/delay members to control the passage of that time deterministically.
/// </pitch>
/// <pledge>
/// With no ambient clock, every member mirrors the system clock exactly.  <see cref="Pause"/> freezes time for the current call context (and contexts it subsequently spawns) until the returned scope is disposed in that same call context; pause scopes nest, an inner disposal restoring the outer paused clock.  While paused, time moves only via <see cref="SkipAhead(TimeSpan)"/>, <see cref="ThreadSleep(TimeSpan)"/>, or <see cref="TaskDelay(TimeSpan)"/>, which advance the paused clock instantly instead of waiting — and ambient timers and timed cancellations scheduled against the paused clock fire synchronously, on the advancing thread, before the call returns, each observing the time it was scheduled for rather than the time the advance ended.  The skip members are for test code only: when the clock is not paused, skips do nothing.  The sleep/delay members skip when the clock is paused and genuinely wait when the clock is not paused.
/// </pledge>
/// <plan>
/// A static facade over <c>Ambient.GetService&lt;IAmbientClock&gt;()</c>: reads use the call-context-local service and fall back to the system timestamp (<see cref="Stopwatch.GetTimestamp"/>, converted exactly to microseconds at that boundary) and <see cref="DateTime.UtcNow"/>.  <see cref="Pause"/> installs a <see cref="PausedAmbientClock"/> as the call-context override through a disposable that restores the prior override; the skip/sleep/delay members skip the clock forward when the current override is a <see cref="PausedAmbientClock"/>.  Every count of time this facade and its stand-ins expose is in microseconds on every platform, so no conversion is needed past that boundary.
/// </plan>
/// <priority>
/// <see cref="IAmbientClock"/>
/// 1. Drop-in fidelity to the framework types over a cleaner API: this facade and the ambient-clock stand-ins built on it (<see cref="AmbientStopwatch"/>, <see cref="AmbientEventTimer"/>, <see cref="AmbientCallbackTimer"/>, <see cref="AmbientRegisteredWaitHandle"/>) mirror their framework namesakes' shapes and semantics exactly, including quirks a fresh design would drop, so that adopting them is a mechanical substitution.  This ranking governs the whole family; a stand-in that improved on its namesake would make adoption a rewrite, and code that is not adopted is not testable. (public)
/// 2. Test determinism over test speed being incidental: while paused, a skip advances the clock instantly and fires the timers and timed cancellations scheduled against it synchronously, before the call returns, each observing the instant it was scheduled for rather than the instant the skip ended.  A sibling that let them fire on their own threads afterwards would be simpler and would make every such test a race. (public)
/// </priority>
/// </remarks>
public static class AmbientClock
{
    private static readonly AmbientService<IAmbientClock> _Clock = Ambient.GetService<IAmbientClock>();
    /// <summary>
    /// Gets whether or not the ambient clock is just the system clock.
    /// </summary>
    /// <remarks>
    /// This property is thread-safe.
    /// </remarks>
    public static bool IsSystemClock => _Clock.Local == null;
    /// <summary>
    /// Gets the number of virtual microseconds elapsed (1,000,000 per second) on every platform.
    /// </summary>
    /// <remarks>
    /// This property is thread-safe.
    /// </remarks>
    public static long Microseconds => _Clock.Local?.Microseconds ?? TimeSpanUtilities.SystemMicroseconds();
    /// <summary>
    /// Gets a <see cref="TimeSpan"/> indicating the amount of virtual time that has elapsed.  Often more convenient than <see cref="Microseconds"/>, but based entirely on its value.
    /// </summary>
    /// <remarks>
    /// This property is thread-safe.
    /// </remarks>
    public static TimeSpan Elapsed => TimeSpanUtilities.MicrosecondsToTimeSpan(_Clock.Local?.Microseconds ?? TimeSpanUtilities.SystemMicroseconds());
    /// <summary>
    /// Gets the current virtual UTC <see cref="DateTime"/>.
    /// </summary>
    /// <remarks>
    /// This property is thread-safe.
    /// </remarks>
    public static DateTime UtcNow => _Clock.Local?.UtcDateTime ?? DateTime.UtcNow;
    /// <summary>
    /// Gets the current virtual local <see cref="DateTime"/>.
    /// </summary>
    /// <remarks>
    /// This property is thread-safe.
    /// </remarks>
    public static DateTime Now => _Clock.Local?.UtcDateTime.ToLocalTime() ?? DateTime.Now;
    /// <summary>
    /// Creates an <see cref="AmbientCancellationTokenSource"/> that cancels after the specified timeout.
    /// </summary>
    /// <param name="timeout">A <see cref="TimeSpan"/> indicating how long to wait before timing out.</param>
    /// <returns>An <see cref="AmbientCancellationTokenSource"/> that will cancel after the specified timeout (if any).</returns>
    [Obsolete("Use new AmbientCancellationTokenSource directly")]
    public static AmbientCancellationTokenSource CreateCancellationTokenSource(TimeSpan timeout)
    {
        return new AmbientCancellationTokenSource(timeout);
    }
    /// <summary>
    /// Creates an <see cref="AmbientCancellationTokenSource"/> that cancels after the specified timeout.
    /// </summary>
    /// <param name="cancellationTokenSource">An optional <see cref="CancellationTokenSource"/> from the framework to use.  If null (the default), creates a cancellation token source that must be manually cancelled.</param>
    /// <returns>An <see cref="AmbientCancellationTokenSource"/> for the specified <see cref="CancellationTokenSource"/>.</returns>
    [Obsolete("Use new AmbientCancellationTokenSource directly")]
    public static AmbientCancellationTokenSource CreateCancellationTokenSource(CancellationTokenSource? cancellationTokenSource = null)
    {
        return new AmbientCancellationTokenSource(cancellationTokenSource);
    }
    /// <summary>
    /// Pauses the time within the current call context so that no time passes until the returned <see cref="IDisposable"/> is disposed or <see cref="SkipAhead(TimeSpan)"/> is called.
    /// </summary>
    /// <remarks>
    /// The returned instance must be disposed in the same call context.  If disposed in a child call context, the first disposal will unpause the clock for all child call contexts.
    /// </remarks>
    public static IDisposable Pause()
    {
        return new ScopedClockPauser();
    }
    /// <summary>
    /// Skips a paused clock ahead the specified amount of time.
    /// If the clock is not paused in the current call context, nothing is done.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <remarks>
    /// Note that negative times are allowed, but should only be used to test weird clock issues.
    /// </remarks>
    /// <param name="microseconds">The number of microseconds to skip ahead.</param>
    public static void SkipAhead(long microseconds)
    {
        if (_Clock.Override is PausedAmbientClock controllable) controllable.SkipAhead(microseconds);
    }
    /// <summary>
    /// Skips a paused clock ahead the specified amount of time.
    /// If the clock is not paused in the current call context, nothing is done.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <remarks>
    /// Note that negative times are allowed, but should only be used to test weird clock issues.
    /// </remarks>
    /// <param name="skipTime">The amount of time to skip ahead.</param>
    public static void SkipAhead(TimeSpan skipTime)
    {
        if (_Clock.Override is PausedAmbientClock controllable) controllable.SkipAhead(TimeSpanUtilities.TimeSpanToMicroseconds(skipTime));
    }
    /// <summary>
    /// The ambient clock equivalent of <see cref="Thread.Sleep(int)"/>.
    /// If the clock is paused, skips the virtual clock forward by the specified number of milliseconds, otherwise calls <see cref="Thread.Sleep(int)"/>.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <remarks>
    /// Note that negative times are allowed, but should only be used to test weird clock issues.
    /// </remarks>
    /// <param name="millisecondsToSleep">The number of milliseconds to sleep.</param>
    public static void ThreadSleep(int millisecondsToSleep)
    {
        if (_Clock.Override is PausedAmbientClock controllable)
        {
            controllable.SkipAhead(millisecondsToSleep * 1000L);
        }
        else
        {
            Thread.Sleep(millisecondsToSleep);
        }
    }
    /// <summary>
    /// The ambient clock equivalent of <see cref="Thread.Sleep(TimeSpan)"/>.
    /// Skips a paused clock ahead the specified amount of time.
    /// If the clock is paused, skips the virtual clock forward by the specified amount, otherwise calls <see cref="Thread.Sleep(TimeSpan)"/>.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <remarks>
    /// Note that negative times are allowed, but should only be used to test weird clock issues.
    /// </remarks>
    /// <param name="skipTime">The amount of time to skip ahead.</param>
    public static void ThreadSleep(TimeSpan skipTime)
    {
        ThreadSleep((int)skipTime.TotalMilliseconds);
    }
    /// <summary>
    /// Asynchronously delays for a specified amount of time.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <param name="millisecondsToDelay">The number of milliseconds to delay.</param>
    private static async ValueTask Delay(long millisecondsToDelay)
    {
        if (_Clock.Override is PausedAmbientClock controllable)
        {
            controllable.SkipAhead(millisecondsToDelay * 1000L);
            await Task.Delay(0);
        }
        else
        {
            await Task.Delay(TimeSpan.FromMilliseconds(millisecondsToDelay));
        }
    }
    /// <summary>
    /// Asynchronously delays for a specified amount of time.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <param name="millisecondsToDelay">The number of milliseconds to delay.</param>
    public static ValueTask TaskDelay(int millisecondsToDelay)
    {
        return Delay(millisecondsToDelay);
    }
    /// <summary>
    /// Asynchronously delays for a specified amount of time.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <param name="delayTime">The amount of time to skip ahead.</param>
    public static ValueTask TaskDelay(TimeSpan delayTime)
    {
        return Delay((long)delayTime.TotalMilliseconds);
    }
    private static async ValueTask Delay(long millisecondsToDelay, CancellationToken cancel)
    {
        if (_Clock.Override is PausedAmbientClock controllable)
        {
            controllable.SkipAhead(millisecondsToDelay * 1000L);
            await Task.Delay(0, cancel);
        }
        else
        {
            await Task.Delay(TimeSpan.FromMilliseconds(millisecondsToDelay), cancel);
        }
    }
    /// <summary>
    /// Asynchronously delays for a specified amount of time.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <param name="millisecondsToDelay">The number of milliseconds to delay</param>
    /// <param name="cancel">A <see cref="CancellationToken"/> that may be used to cancel the delay.</param>
    public static ValueTask TaskDelay(int millisecondsToDelay, CancellationToken cancel)
    {
        return Delay(millisecondsToDelay, cancel);
    }
    /// <summary>
    /// Asynchronously delays for a specified amount of time.
    /// This method should only ever be called from test code that controls the passage of time.
    /// Calling it from non-test code will likely cause unexpected behavior for other code.
    /// </summary>
    /// <param name="delayTime">The amount of time to skip ahead.</param>
    /// <param name="cancel">A <see cref="CancellationToken"/> that may be used to cancel the delay.</param>
    public static ValueTask TaskDelay(TimeSpan delayTime, CancellationToken cancel)
    {
        return Delay((long)delayTime.TotalMilliseconds, cancel);
    }

    private sealed class ScopedClockPauser : IDisposable
    {
        private readonly IAmbientClock? _clockToRestore;

        internal ScopedClockPauser()
        {
            _clockToRestore = _Clock.Override;
            _Clock.Override = new PausedAmbientClock();
        }

        #region IDisposable Support
        private bool _disposed; // to detect redundant calls

        private void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _Clock.Override = _clockToRestore;
                }
                _disposed = true;
            }
        }
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in Dispose(bool disposing) above.
            Dispose(true);
        }
        #endregion
    }
    /// <summary>
    /// An ambient clock which only moves time forward when explicitly told to do so.
    /// </summary>
    /// <remarks>
    /// <pitch>The controllable clock installed by <see cref="AmbientClock.Pause"/>: time stands perfectly still until the test says otherwise.</pitch>
    /// <pledge><see cref="IAmbientClock"/></pledge>
    /// <pledge>Time moves only through <see cref="SkipAhead(long)"/>, and never backwards except when explicitly asked to.  A skip does not jump straight to its destination: the clock stops at each callback scheduled along the way, in chronological order, reading that callback's due time while its sink is notified, and settles at the requested time once nothing further is due.  Callbacks therefore observe the time they were scheduled for rather than the time the skip ended, which is what lets a rescheduling callback compute its next deadline the same way it would against the system clock.  Sinks are notified synchronously on the calling thread; <see cref="SkipAhead(long)"/> must be called by only one thread at a time and never (directly or indirectly) from a <see cref="IAmbientClockTimeChangedNotificationSink.TimeChanged"/> notification.</pledge>
    /// <plan>Captures the system timestamp (in microseconds) once at construction as the frozen base time and adds an <see cref="Interlocked"/>-maintained elapsed-microsecond counter; the UTC date-time is derived from the same microsecond value, so the two views always agree.  Sinks are held in a <see cref="ConcurrentHashSet{T}"/>.  Skipping re-scans the sinks for the soonest <see cref="IAmbientClockScheduledCallbackSource.NextScheduledCallbackMicroseconds"/> still ahead of the clock on every pass rather than planning the whole skip up front, which is what makes callbacks that reschedule themselves fall out correctly; the cost is a scan per delivered callback, which is deliberately traded for fidelity since this clock exists only for testing.  Sinks that schedule nothing are simply passed the whole span.</plan>
    /// </remarks>
    internal class PausedAmbientClock : IAmbientClock
    {
        private readonly ConcurrentHashSet<IAmbientClockTimeChangedNotificationSink> _notificationSinks = new();
        private readonly long _baseMicroseconds;
        private long _elapsedMicroseconds;

        /// <summary>
        /// Constructs an ambient clock that is paused at the current date-time and only moves time forward when explicitly told to do so.
        /// </summary>
        public PausedAmbientClock()
        {
            _baseMicroseconds = TimeSpanUtilities.SystemMicroseconds();
            // make sure that subsequent operations don't get a timestamp earlier than this
            Thread.MemoryBarrier();
        }
        /// <summary>
        /// Gets the number of microseconds elapsed.
        /// </summary>
        /// <remarks>
        /// This property is thread-safe.
        /// </remarks>
        public long Microseconds => _baseMicroseconds + _elapsedMicroseconds;
        /// <summary>
        /// Gets the current UTC <see cref="DateTime"/>.
        /// </summary>
        /// <remarks>
        /// This property is thread-safe.
        /// </remarks>
        public DateTime UtcDateTime => UtcDateTimeFromMicroseconds(_baseMicroseconds + _elapsedMicroseconds);

        private static DateTime UtcDateTimeFromMicroseconds(long microseconds)
        {
            return new DateTime(TimeSpanUtilities.TimestampToDateTime(microseconds), DateTimeKind.Utc);
        }

        /// <summary>
        /// Registers a time changed notification sink with this ambient clock.
        /// </summary>
        /// <param name="sink">An <see cref="IAmbientClockTimeChangedNotificationSink"/> that will receive notifications when the time is changed.</param>
        /// <returns>true if the registration was successful, false if the specified sink was already registered.</returns>
        public bool RegisterTimeChangedNotificationSink(IAmbientClockTimeChangedNotificationSink sink)
        {
            return _notificationSinks.Add(sink);
        }
        /// <summary>
        /// Deregisters a time changed notification sink with this ambient clock.
        /// </summary>
        /// <param name="sink">An <see cref="IAmbientClockTimeChangedNotificationSink"/> that will receive notifications when the time is changed.</param>
        /// <returns>true if the deregistration was successful, false if the specified sink was not registered.</returns>
        public bool DeregisterTimeChangedNotificationSink(IAmbientClockTimeChangedNotificationSink sink)
        {
            return _notificationSinks.Remove(sink);
        }

        /// <summary>
        /// Moves the clock forward by the specified number of microseconds.
        /// </summary>
        /// <remarks>
        /// Note that negative times are allowed, but should only be used to test weird clock issues.
        /// </remarks>
        /// <param name="microseconds">The number of microseconds to move forward.</param>
        /// <remarks>This function is not thread-safe and must only be called by one thread at a time.  It must not be called directly or indirectly from a <see cref="IAmbientClockTimeChangedNotificationSink.TimeChanged"/> implementation.</remarks>
        public void SkipAhead(long microseconds)
        {
            long startMicroseconds = _baseMicroseconds + _elapsedMicroseconds;
            long targetMicroseconds = startMicroseconds + microseconds;
            long positionMicroseconds = startMicroseconds;
            // walk forward through the scheduled callbacks in chronological order, stopping the clock at each one before notifying, so that every callback observes the time it was scheduled for
            // each pass re-asks for the soonest deadline, so callbacks that reschedule themselves are picked up at their new time, exactly as they would be by the system clock
            for (long? nextMicroseconds = SoonestScheduledCallback(positionMicroseconds, targetMicroseconds); nextMicroseconds != null; nextMicroseconds = SoonestScheduledCallback(positionMicroseconds, targetMicroseconds))
            {
                MoveTo(nextMicroseconds.Value);
                NotifyTimeChanged(positionMicroseconds, nextMicroseconds.Value);
                positionMicroseconds = nextMicroseconds.Value;
            }
            // settle at the requested time--this is the only step taken when nothing is scheduled, including when moving backwards
            MoveTo(targetMicroseconds);
            NotifyTimeChanged(positionMicroseconds, targetMicroseconds);
        }
        /// <summary>
        /// Gets the soonest time any registered sink has a callback scheduled after <paramref name="afterMicroseconds"/> and no later than <paramref name="throughMicroseconds"/>, or null if there is none.
        /// </summary>
        /// <param name="afterMicroseconds">The time the clock currently sits at.  Callbacks due at or before this have already been delivered.</param>
        /// <param name="throughMicroseconds">The time the clock is moving to.  Callbacks due after this are not part of this move.</param>
        private long? SoonestScheduledCallback(long afterMicroseconds, long throughMicroseconds)
        {
            long? soonestMicroseconds = null;
            foreach (IAmbientClockTimeChangedNotificationSink notificationSink in _notificationSinks)
            {
                long? dueMicroseconds = (notificationSink as IAmbientClockScheduledCallbackSource)?.NextScheduledCallbackMicroseconds;
                if (dueMicroseconds == null || dueMicroseconds.Value <= afterMicroseconds || dueMicroseconds.Value > throughMicroseconds) continue;
                if (soonestMicroseconds == null || dueMicroseconds.Value < soonestMicroseconds.Value) soonestMicroseconds = dueMicroseconds;
            }
            return soonestMicroseconds;
        }
        private void MoveTo(long microseconds)
        {
            Interlocked.Exchange(ref _elapsedMicroseconds, microseconds - _baseMicroseconds);
        }
        private void NotifyTimeChanged(long oldMicroseconds, long newMicroseconds)
        {
            // notify any subscribers
            foreach (IAmbientClockTimeChangedNotificationSink notificationSink in _notificationSinks)
            {
                notificationSink.TimeChanged(this, oldMicroseconds, newMicroseconds, UtcDateTimeFromMicroseconds(oldMicroseconds), UtcDateTimeFromMicroseconds(newMicroseconds));
            }
        }
        /// <summary>
        /// Moves the clock forward by the specified amount of time.
        /// </summary>
        /// <remarks>
        /// Note that negative times are allowed, but should only be used to test weird clock issues.
        /// </remarks>
        /// <param name="time">A <see cref="TimeSpan"/> indicating how much to move forward.</param>
        /// <remarks>This function is not thread-safe and must only be called by one thread at a time.  It must not be called directly or indirectly from a <see cref="IAmbientClockTimeChangedNotificationSink.TimeChanged"/> implementation.</remarks>
        public void SkipAhead(TimeSpan time)
        {
            SkipAhead(TimeSpanUtilities.TimeSpanToMicroseconds(time));
        }
    }
}
/// <summary>
/// A helper class that implements the same methods and properties as <see cref="Stopwatch"/> but uses an ambient clock if one is available.
/// When an ambient clock is not available, should behave identically to <see cref="Stopwatch"/>.
/// </summary>
/// <remarks>
/// AmbientStopwatch measures elapsed time.  It has two states, running and paused.  It can be constructed in either state, but uses the running state by default.
/// While running, <see cref="ElapsedMicroseconds"/> will return successively increasing values (or equal values if it is called faster than the resolution of the underlying clock).
/// While not running, <see cref="ElapsedMicroseconds"/> will return the same value, indicating the number of microseconds that were previously accumulated after construction or the last call to <see cref="Reset"/> and while running.
/// AmbientStopwatch is not thread-safe, but neither is <see cref="Stopwatch"/>.
/// Threadsafe versions would be possible to implement but are much more complicated due to the race caused by the state, the start time, and the previously-accumulated microseconds being stored separately.
/// AmbientStopwatch does not support changing the clock implementation after construction.
/// <pitch>A <see cref="Stopwatch"/> lookalike whose elapsed time follows the ambient clock, so duration-measuring code stays deterministically testable under a paused clock while behaving identically to <see cref="Stopwatch"/> when no ambient clock is registered.</pitch>
/// <pledge>Behaves like <see cref="Stopwatch"/> under the running/paused state rules described above; the clock it observes is fixed at construction, and when that clock is virtual, elapsed time accumulates only as the virtual clock is advanced.  Like <see cref="Stopwatch"/>, instances are not thread-safe.</pledge>
/// <plan>Stores the bound <see cref="IAmbientClock"/> (null meaning the system clock) plus two microsecond counters — microseconds accumulated while previously running and the timestamp of the last resume; <see cref="ElapsedMicroseconds"/> is computed from those on demand, so starting and stopping cost nothing beyond a clock read.</plan>
/// </remarks>
public sealed class AmbientStopwatch
{
    private static readonly AmbientService<IAmbientClock> _Clock = Ambient.GetService<IAmbientClock>();

    private readonly IAmbientClock? _clock;
    private long _accumulatedMicroseconds;
    private long _resumeMicroseconds;

    /// <summary>
    /// Returns a newly constructed <see cref="AmbientStopwatch"/> that has been started.
    /// </summary>
#pragma warning disable CA1711  // the analyzer incorrectly thinks this method is a replacement to Start, but it is not--it literally starts a *new* stopwatch (exactly like the framework itself)
    public static AmbientStopwatch StartNew()
#pragma warning restore CA1711
    {
        return new AmbientStopwatch(true);
    }

    /// <summary>
    /// Constructs an AmbientStopwatch using the local ambient clock if there is one.
    /// </summary>
    /// <param name="run">Whether or not to start the stopwatch running.  Default is false (to match <see cref="Stopwatch"/>).</param>
    public AmbientStopwatch(bool run = false)
        : this(_Clock.Local, run)
    {
    }
    /// <summary>
    /// Constructs an AmbientStopwatch using a specified <see cref="IAmbientClock"/>.  This overload is mainly for testing functionality without depending on the ambient environment.
    /// </summary>
    /// <param name="clock">The <see cref="IAmbientClock"/> to use, or null to use the system clock.</param>
    /// <param name="run">Whether or not the stopwatch should start in a running state (as opposed to a paused state).</param>
    public AmbientStopwatch(IAmbientClock? clock, bool run = true)
    {
        _clock = clock;
        _resumeMicroseconds = Microseconds;
        IsRunning = run;
    }
    /// <summary>
    /// Gets a timestamp, in microseconds on every platform, that may be used to determine how many microseconds have elapsed between calls.
    /// The timestamp is retrieved from the default local ambient clock.
    /// </summary>
    /// <returns>A timestamp.</returns>
    public static long GetTimestamp()
    {
        return _Clock.Local?.Microseconds ?? TimeSpanUtilities.SystemMicroseconds();
    }
    /// <summary>
    /// Gets the frequency of the stopwatch: 1,000,000 on every platform, because <see cref="ElapsedMicroseconds"/> and <see cref="GetTimestamp"/> are in microseconds.  Unlike <see cref="Stopwatch.Frequency"/>, this never varies by platform.
    /// </summary>
    public static long Frequency => TimeSpanUtilities.MicrosecondsPerSecond;    // Stopwatch.Frequency is 1,000,000,000 on x86 linux but only 10,000,000 on windows, so the system timestamp is converted to microseconds instead
    /// <summary>
    /// Gets whether or not the stopwatch supports high resolution.
    /// </summary>
    public static bool IsHighResolution => Stopwatch.IsHighResolution;
    /// <summary>
    /// Gets the microseconds as determined by the clock, or the system clock if there is no clock.
    /// </summary>
    private long Microseconds => _clock?.Microseconds ?? TimeSpanUtilities.SystemMicroseconds();
    /// <summary>
    /// Gets the virtual number of microseconds (<see cref="Frequency"/> per second on every platform) elapsed while the stopwatch was (or is) running.
    /// </summary>
    /// <remarks>
    /// The number of accumulated microseconds can remain the same or go up on subsequent calls, but should never go down.  
    /// Bugs in .NET implementations prior to 4.0 caused the system clock to sometimes go backwards.
    /// Even in .NET 4.0+, the clock can incorrectly jump forward and then freeze, but this should only happen on systems with buggy hardware, system drivers, or buggy virtualization implementations.
    /// Arithmetic wraparound is technically possible, though in practice, at least on Windows, this should not happen unless the stopwatch has run for at least 100 years (50 years before it goes negative).
    /// In most cases, time spans measured in years should use <see cref="DateTime"/> instead of stopwatches.
    /// </remarks>
    public long ElapsedMicroseconds => IsRunning ? (Microseconds - _resumeMicroseconds + _accumulatedMicroseconds) : _accumulatedMicroseconds;
    /// <summary>
    /// Gets a <see cref="TimeSpan"/> representing the time elapsed.  Based entirely on <see cref="ElapsedMicroseconds"/> and the (system-constant) resolution of the clock.
    /// </summary>
    public TimeSpan Elapsed => TimeSpanUtilities.MicrosecondsToTimeSpan(ElapsedMicroseconds);
    /// <summary>
    /// Gets a <see cref="TimeSpan"/> representing the time elapsed.  Based entirely on <see cref="ElapsedMicroseconds"/> and the (system-constant) resolution of the clock.
    /// </summary>
    public long ElapsedMilliseconds => (long)Elapsed.TotalMilliseconds;
    /// <summary>
    /// Gets whether or not the stopwatch is currently running.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Stops the stopwatch so that it temporarily stops accumulating time.  While paused, <see cref="ElapsedMicroseconds"/> will return the same value.
    /// </summary>
    public void Stop()
    {
        // pause--was it *not* paused before?
        if (IsRunning)
        {
            long microsecondsAccumulated = Microseconds - _resumeMicroseconds;
            IsRunning = false;
            _accumulatedMicroseconds = microsecondsAccumulated;
        }
    }
    /// <summary>
    /// Starts the stopwatch so that time begins accumulating (again).
    /// <see cref="ElapsedMicroseconds"/> will subsequently return increasing values (or the same value if called faster than the resolution of the underlying clock).
    /// </summary>
    public void Start()
    {
        // start--was it *not* started before?
        if (!IsRunning)
        {
            long resumeMicroseconds = Microseconds;
            IsRunning = true;
            _resumeMicroseconds = resumeMicroseconds;
        }
    }
    /// <summary>
    /// Starts the stopwatch so that time begins accumulating (again).
    /// <see cref="ElapsedMicroseconds"/> will subsequently return increasing values (or the same value if called faster than the resolution of the underlying clock).
    /// </summary>
    public void Restart()
    {
        _accumulatedMicroseconds = 0;
        _resumeMicroseconds = Microseconds;
        IsRunning = true;
    }
    /// <summary>
    /// Stops the stopwatch and resets the elapsed time to zero.
    /// </summary>
    public void Reset()
    {
        Stop();
        _accumulatedMicroseconds = 0;
    }
}
/// <summary>
/// A helper class that implements the same methods and properties as <see cref="System.Timers.Timer"/> but uses an ambient clock if one is available.
/// When an ambient clock is not available, should behave identically to <see cref="System.Timers.Timer"/>.
/// Note that whether the timer uses the system time or the ambient time is only determined at construction time.
/// </summary>
/// <remarks>
/// AmbientEventTimer is thread-safe.
/// <pitch>A drop-in <see cref="System.Timers.Timer"/> whose <see cref="Elapsed"/> event rides the ambient clock when one is registered at construction, so periodic logic can be driven deterministically from tests by skipping virtual time — and behaves identically to the system timer otherwise.</pitch>
/// <pledge><see cref="IAmbientClockTimeChangedNotificationSink"/></pledge>
/// <pledge>Which clock the timer observes is fixed at construction (a call-context clock such as one installed by <see cref="AmbientClock.Pause"/> is included).  Behavior is that of <see cref="System.Timers.Timer"/> with virtual time substituted for system time — including which intervals are rejected and with which exception, since the interval reaches the base class before anything else looks at it.  That is deliberately stated by reference rather than restated here, so that this timer tracks any future change to the framework's behavior instead of contradicting it.  What differs, because it cannot be inferred from the framework type: under an ambient clock <see cref="Elapsed"/> is raised synchronously on the thread advancing the clock rather than on a thread-pool thread, nothing is ever raised while virtual time stands still, and any <see cref="ArgumentException.ParamName"/> names this type's own parameter rather than the framework's.</pledge>
/// <plan>When bound to an ambient clock, the base <see cref="System.Timers.Timer"/> stays permanently disabled and the instance instead registers itself as a time-changed sink, tracking its period and next-raise deadline in microseconds with <see cref="Interlocked"/> operations, and reporting that deadline through <see cref="IAmbientClockScheduledCallbackSource"/> so a virtual clock can stop there before notifying.  Each notification re-reads the scheduling state on every pass rather than caching it, so a handler that reschedules or disables the timer is honored immediately; the schedule is advanced with a compare-exchange that stands down when the handler already moved it.  Event arguments are manufactured through the framework's non-public <see cref="System.Timers.ElapsedEventArgs"/> constructor via reflection, and subscribers are kept in a private event holder rather than the base event.  Disposal deregisters the sink.  With no ambient clock, every member falls straight through to the base class.</plan>
/// </remarks>
public class AmbientEventTimer : System.Timers.Timer, IAmbientClockTimeChangedNotificationSink, IAmbientClockScheduledCallbackSource
{
#if NET6_0_OR_GREATER
    private static readonly System.Reflection.ConstructorInfo _ElapsedEventArgsConstructor = typeof(System.Timers.ElapsedEventArgs).GetConstructor(
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public, null,
        new Type[] { typeof(DateTime) }, null)!;    // since we know the type, we know that this constructor will be found
#else
    private static readonly System.Reflection.ConstructorInfo _ElapsedEventArgsConstructor = typeof(System.Timers.ElapsedEventArgs).GetConstructor(
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null,
        new Type[] { typeof(long) }, null)!;    // since we know the type, we know that this constructor will be found
#endif
    private static readonly AmbientService<IAmbientClock> _Clock = Ambient.GetService<IAmbientClock>();

    /// <summary>The clock scheduled timers should observe.  <see cref="AmbientService{T}.Local"/> already folds in any context <see cref="AmbientService{T}.Override"/> (e.g. a clock installed by <see cref="AmbientClock.Pause"/>), so this yields that clock and scheduled timers observe virtual time skips.</summary>
    private static IAmbientClock? SchedulingClock => _Clock.Override ?? _Clock.Local;

    private readonly IAmbientClock? _clock;           // if this is null, everything falls through to the base class (ie. the system implementation)
    private long _periodMicroseconds;
    private long _nextRaiseMicroseconds;
    private int _autoReset;
    private int _enabled;
#pragma warning disable CS0649 // is never assigned a value
#pragma warning disable IDE0044 // Add readonly modifier
    private EventHolder _eventHolder;  // NOTE: making this readonly screws up *everything*
#pragma warning restore IDE0044 // Add readonly modifier
#pragma warning restore CS0649 // is never assigned a value

    private struct EventHolder
    {
        public event System.Timers.ElapsedEventHandler Elapsed;
        public readonly void RaiseElapsed(object sender)
        {
            DateTime now = AmbientClock.UtcNow;
#if NET6_0_OR_GREATER
            System.Timers.ElapsedEventArgs args = (System.Timers.ElapsedEventArgs)_ElapsedEventArgsConstructor.Invoke(new object[] { now });
#else
            long fileTime = now.ToFileTime();
            System.Timers.ElapsedEventArgs args = (System.Timers.ElapsedEventArgs)_ElapsedEventArgsConstructor.Invoke(new object[] { fileTime });
#endif
            Elapsed?.Invoke(sender, args);
        }
    }

    /// <summary>
    /// Constructs an AmbientEventTimer using the ambient clock with a period of 100ms.
    /// The timer starts with <see cref="AutoReset"/> set to true and <see cref="Enabled"/> set to false.
    /// </summary>
    public AmbientEventTimer()
        : this(SchedulingClock)
    {
    }
    /// <summary>
    /// Constructs an AmbientEventTimer using the ambient clock and the specified period.
    /// The timer starts with <see cref="AutoReset"/> set to true and <see cref="Enabled"/> set to false.
    /// </summary>
    /// <param name="milliseconds">The number of milliseconds indicating how often the <see cref="Elapsed"/> event should be raised.</param>
    public AmbientEventTimer(double milliseconds)
        : this(SchedulingClock, milliseconds)
    {
    }
    /// <summary>
    /// Constructs an AmbientEventTimer using the ambient clock and the specified period.
    /// The timer starts with <see cref="AutoReset"/> set to true and <see cref="Enabled"/> set to false.
    /// </summary>
    /// <param name="period">A <see cref="TimeSpan"/> indicating how often the <see cref="Elapsed"/> event should be raised.</param>
    public AmbientEventTimer(TimeSpan period)
        : this(SchedulingClock, period)
    {
    }
    /// <summary>
    /// Constructs an AmbientEventTimer that will use the specified clock to determine when to raise the <see cref="Elapsed"/> event.
    /// The timer starts with <see cref="AutoReset"/> set to true and <see cref="Enabled"/> set to false.
    /// </summary>
    /// <param name="clock">The <see cref="IAmbientClock"/> to use to determine when to raise the <see cref="Elapsed"/> event, or null to use the system clock.</param>
    public AmbientEventTimer(IAmbientClock? clock)
        : base()
    {
        _clock = clock;
        InitializeAmbientScheduling();
    }
    /// <summary>
    /// Constructs an AmbientEventTimer that will use the specified period and clock to determine when to raise the <see cref="Elapsed"/> event.
    /// The timer starts with <see cref="AutoReset"/> set to true and <see cref="Enabled"/> set to false.
    /// </summary>
    /// <param name="clock">The <see cref="IAmbientClock"/> to use to determine when to raise the <see cref="Elapsed"/> event.</param>
    /// <param name="period">A <see cref="TimeSpan"/> indicating how often the <see cref="Elapsed"/> event should be raised.  Periods that <see cref="System.Timers.Timer"/> rejects are rejected here identically, including zero.</param>
    public AmbientEventTimer(IAmbientClock? clock, TimeSpan period)
        : this(clock, period.TotalMilliseconds)
    {
    }
    /// <summary>
    /// Constructs an AmbientEventTimer that will use the specified period and clock to determine when to raise the <see cref="Elapsed"/> event.
    /// </summary>
    /// <remarks>
    /// The period goes to the base <see cref="System.Timers.Timer"/> constructor before anything else looks at it, so an invalid period is rejected by the framework itself rather than by a conversion on the way in.
    /// </remarks>
    /// <param name="clock">The <see cref="IAmbientClock"/> to use to determine when to raise the <see cref="Elapsed"/> event.</param>
    /// <param name="milliseconds">The number of milliseconds indicating how often the <see cref="Elapsed"/> event should be raised.</param>
    private AmbientEventTimer(IAmbientClock? clock, double milliseconds)
        : base(milliseconds)
    {
        _clock = clock;
        InitializeAmbientScheduling();
    }
    /// <summary>
    /// Sets up the virtual scheduling state, using the interval the base class has already validated and stored.
    /// </summary>
    private void InitializeAmbientScheduling()
    {
        _autoReset = 1;
        // no clock, so use the base system timer
        if (_clock == null) return;
        // disable the system timer (it should be disabled anyway, but just in case)
        base.Enabled = false;

        long nowMicroseconds = _clock.Microseconds;
        _periodMicroseconds = PeriodMicroseconds(base.Interval);
        _nextRaiseMicroseconds = nowMicroseconds + _periodMicroseconds;
        _enabled = 0;
        _clock.RegisterTimeChangedNotificationSink(this);
    }
    /// <summary>
    /// Converts an interval in milliseconds that <see cref="System.Timers.Timer"/> has already accepted into microseconds.
    /// </summary>
    /// <remarks>
    /// <see cref="System.Timers.Timer"/> accepts some intervals that <see cref="TimeSpan"/> cannot represent (NaN, most notably), so those become a period of zero, which never elapses.  Rejecting them here instead would throw where the system timer does not.
    /// </remarks>
    /// <param name="milliseconds">The interval in milliseconds, as validated and stored by the base class.</param>
    private static long PeriodMicroseconds(double milliseconds)
    {
        if (double.IsNaN(milliseconds) || milliseconds <= 0.0 || milliseconds > TimeSpan.MaxValue.TotalMilliseconds) return 0;
        return TimeSpanUtilities.TimeSpanToMicroseconds(TimeSpan.FromMilliseconds(milliseconds));
    }
    /// <summary>
    /// Receives notification that the ambient clock time was changed.
    /// </summary>
    /// <param name="clock">The <see cref="IAmbientClock"/> whose time was changed.</param>
    /// <param name="oldMicroseconds">The old number of elapsed microseconds.</param>
    /// <param name="newMicroseconds">The new number of elapsed microseconds.</param>
    /// <param name="oldUtcDateTime">The old UTC <see cref="DateTime"/>.</param>
    /// <param name="newUtcDateTime">The new UTC <see cref="DateTime"/>.</param>
    public void TimeChanged(IAmbientClock clock, long oldMicroseconds, long newMicroseconds, DateTime oldUtcDateTime, DateTime newUtcDateTime)
    {
        // there should be a clock if we get here
        Debug.Assert(_clock != null && !((System.Timers.Timer)this).Enabled);
        // loop because it's possible that we need to raise the event more than once
        // the handler may reschedule or disable the timer, so the scheduling state is re-read on every pass rather than cached across the loop
        while (_enabled != 0)
        {
            // was it not time to raise before, but it is now?
            long raiseMicroseconds = _nextRaiseMicroseconds;
            if (raiseMicroseconds <= oldMicroseconds || raiseMicroseconds > newMicroseconds) break;
            long periodMicroseconds = _periodMicroseconds;
            bool autoReset = (_autoReset != 0);
            _eventHolder.RaiseElapsed(this);
            // should we reset for another period?
            if (!autoReset || periodMicroseconds == 0) break;
            // move to the next period, but stand down if the handler already rescheduled us, because that reschedule wins
            Interlocked.CompareExchange(ref _nextRaiseMicroseconds, raiseMicroseconds + periodMicroseconds, raiseMicroseconds);
            // loop around again to check to see if we need to be raised again
        }
    }
    /// <summary>
    /// Gets the time the <see cref="Elapsed"/> event is next due to be raised, or null if the timer is not enabled.
    /// </summary>
    long? IAmbientClockScheduledCallbackSource.NextScheduledCallbackMicroseconds => (_enabled != 0) ? _nextRaiseMicroseconds : null;
    /// <summary>
    /// Gets or sets whether or not the event resets and fires again after being raised.
    /// </summary>
    public new bool AutoReset
    {
        get
        {
            return (_clock != null) ? (_autoReset != 0) : base.AutoReset;
        }
        set
        {
            if (_clock != null)
            {
                Interlocked.Exchange(ref _autoReset, value ? 1 : 0);
            }
            else
            {
                base.AutoReset = value;
            }
        }
    }
    /// <summary>
    /// Gets or sets whether or not the timer is enabled (ie. whether or not it will raise the <see cref="Elapsed"/> event.
    /// </summary>
    public new bool Enabled
    {
        get { return (_clock != null) ? (_enabled != 0) : base.Enabled; }
        set
        {
            if (_clock != null)
            {
                int oldValue = Interlocked.Exchange(ref _enabled, value ? 1 : 0);
                // are we enabling and it was NOT enabled before?  set up the next raise
                if (value && oldValue == 0) SetupNextRaise();
            }
            else
            {
                base.Enabled = value;
            }
        }
    }
    /// <summary>
    /// Gets or sets the interval (in milliseconds) for the timer.
    /// </summary>
    public new double Interval
    {
        // the base class holds the interval in both cases, so that it validates and reports exactly what the system timer would
        get { return base.Interval; }
        set
        {
            base.Interval = value;
            if (_clock != null)
            {
                Interlocked.Exchange(ref _periodMicroseconds, PeriodMicroseconds(value));
                // are we enabled?
                if (_enabled != 0) SetupNextRaise();
            }
        }
    }
    private void SetupNextRaise()
    {
        Debug.Assert(_clock != null);
        long now = _clock!.Microseconds;   // this function is only called where _clock is not null
        Interlocked.Exchange(ref _nextRaiseMicroseconds, now + _periodMicroseconds);
    }

    /// <summary>
    /// Starts the timer running so that the <see cref="Elapsed"/> event can be raised.
    /// </summary>
    public new void Start()
    {
        if (_clock != null)
        {
            Interlocked.Exchange(ref _enabled, 1);
            SetupNextRaise();
        }
        else
        {
            base.Start();
        }
    }

    /// <summary>
    /// Stops the timer running so that the <see cref="Elapsed"/> will not be raised until <see cref="Start"/> is called.
    /// </summary>
    public new void Stop()
    {
        if (_clock != null)
        {
            Interlocked.Exchange(ref _enabled, 0);
        }
        else
        {
            base.Stop();
        }
    }
    /// <summary>
    /// An event that is raised each time the specified period elapses.
    /// </summary>
    public new event System.Timers.ElapsedEventHandler Elapsed
    {
        add
        {
            if (_clock == null)
            {
                base.Elapsed += value;
            }
            else
            {
                _eventHolder.Elapsed += value;
            }
        }
        remove
        {
            if (_clock == null)
            {
                base.Elapsed -= value;
            }
            else
            {
                _eventHolder.Elapsed -= value;
            }
        }
    }
    /// <summary>
    /// Disposes of this instance.  Call this base class when overriding.
    /// </summary>
    /// <param name="disposing">Whether or not the instance is being disposed (as opposed to finalized).</param>
    protected override void Dispose(bool disposing)
    {
        if (_clock != null)
        {
            Enabled = false;
            _clock.DeregisterTimeChangedNotificationSink(this);
        }
        base.Dispose(disposing);
    }
}
/// <summary>
/// A helper class that implements the same methods and properties as <see cref="System.Threading.Timer"/> but uses an ambient clock if one is available.
/// When an ambient clock is not available, should behave identically to <see cref="System.Threading.Timer"/>.
/// Note that whether the timer uses the system time or the ambient time is only determined at construction time.
/// </summary>
/// <remarks>
/// AmbientCallbackTimer is thread-safe.
/// <pitch>A drop-in <see cref="System.Threading.Timer"/> whose callbacks ride the ambient clock when one is registered at construction, making callback-based scheduling deterministically testable through virtual time skips; identical to the system timer otherwise.</pitch>
/// <pledge><see cref="IAmbientClockTimeChangedNotificationSink"/></pledge>
/// <pledge>Which clock is observed is fixed at construction.  Behavior is that of <see cref="System.Threading.Timer"/> with virtual time substituted for system time, including which due times and periods are rejected and with which exception — deliberately stated by reference rather than restated here, so that this timer tracks any future change to the framework's behavior instead of contradicting it.  What differs, because it cannot be inferred from the framework type: under an ambient clock the callback is invoked synchronously on the thread advancing the clock rather than on a thread-pool thread, <see cref="Dispose(WaitHandle)"/> signals the handle immediately since synchronous callbacks mean there is never an in-flight one to wait for, and any <see cref="ArgumentException.ParamName"/> names this type's own parameter rather than the framework's.</pledge>
/// <plan>Holds exactly one of an <see cref="IAmbientClock"/> or a real <see cref="System.Threading.Timer"/>: the ambient path registers as a time-changed sink and tracks due time, period, and next-raise deadline in microseconds, settling enable/disable races with <see cref="Interlocked"/> exchanges and reporting the deadline through <see cref="IAmbientClockScheduledCallbackSource"/> so a virtual clock can stop there before notifying, while the system path forwards every member to the wrapped timer.  Each notification re-reads the scheduling state on every pass rather than caching it, which is what lets a callback that re-arms the timer be honored immediately instead of the loop running on against a stale deadline.  A static count of live ambient-clock timers backs <c>ActiveCount</c> alongside the framework's own count.  Disposal routes through <see cref="Change(TimeSpan, TimeSpan)"/> to deregister the sink.</plan>
/// </remarks>
public sealed class AmbientCallbackTimer : MarshalByRefObject, IAmbientClockTimeChangedNotificationSink, IAmbientClockScheduledCallbackSource,
#if NETCOREAPP3_1 || NET5_0_OR_GREATER
    IAsyncDisposable, 
#endif
    IDisposable
{
    private static readonly AmbientService<IAmbientClock> _Clock = Ambient.GetService<IAmbientClock>();
    private const long MaxSupportedTimeoutMilliseconds = 0xFFFFFFFE;    // the same limit System.Threading.Timer enforces
    private static readonly ManualResetEvent _AlwaysSignaled = new(true);
    private static readonly object _UseTimerInstanceForStateIndicator = new();
    private static long _TimerCount;

#if NETCOREAPP3_1 || NET5_0_OR_GREATER
    /// <summary>
    /// Gets the number of <see cref="AmbientCallbackTimer"/>s and <see cref="System.Threading.Timer"/> that are currently active.
    /// Does not double-count <see cref="AmbientCallbackTimer"/> that pass through to a <see cref="System.Threading.Timer"/>.
    /// </summary>
    public static long ActiveCount => _TimerCount + Timer.ActiveCount;
#endif

    private readonly TimerCallback _callback;
    private readonly object? _state;
    private readonly IAmbientClock? _clock;           // exactly one of _clock and _timer should be null
    private readonly System.Threading.Timer? _timer;

    private long _periodMicroseconds;
    private long _nextRaiseMicroseconds;
    private int _autoReset;
    private int _enabled;
    private bool _disposed; // To detect redundant calls

    /// <summary>
    /// Constructs an AmbientCallbackTimer using the ambient clock.  The timer will not be set to call the callback.
    /// </summary>
    /// <param name="callback">A <see cref="TimerCallback"/> that is called when the time elapses.</param>
    public AmbientCallbackTimer(TimerCallback callback)
        : this(_Clock.Local, callback, _UseTimerInstanceForStateIndicator, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan)
    {
    }
    /// <summary>
    /// Constructs an AmbientCallbackTimer using the ambient clock and the specified period.
    /// </summary>
    /// <param name="callback">A <see cref="TimerCallback"/> that is called when the time elapses.</param>
    /// <param name="state">The state <see cref="object"/> to pass to the callback, or null if no such object is needed.</param>
    /// <param name="dueTime">The number of milliseconds to delay before calling the callback.  <see cref="Timeout.Infinite"/> to prevent the timer from starting.  Zero to start the timer immediately.</param>
    /// <param name="period">The number of milliseconds between callbacks.  <see cref="Timeout.Infinite"/> to disable periodic signaling.</param>
    public AmbientCallbackTimer(TimerCallback callback, object? state, int dueTime, int period)
        : this(_Clock.Local, callback, state, TimeSpan.FromMilliseconds(dueTime), TimeSpan.FromMilliseconds(period))
    {
    }
    /// <summary>
    /// Constructs an AmbientCallbackTimer using the ambient clock and the specified period.
    /// </summary>
    /// <param name="callback">A <see cref="TimerCallback"/> that is called when the time elapses.</param>
    /// <param name="state">The state <see cref="object"/> to pass to the callback.</param>
    /// <param name="dueTime">The number of milliseconds to delay before calling the callback.  <see cref="Timeout.Infinite"/> to prevent the timer from starting.  Zero to start the timer immediately.</param>
    /// <param name="period">The number of milliseconds between callbacks.  <see cref="Timeout.Infinite"/> to disable periodic signaling.</param>
    [CLSCompliant(false)]
    public AmbientCallbackTimer(TimerCallback callback, object? state, uint dueTime, uint period)
        : this(_Clock.Local, callback, state, TimeSpan.FromMilliseconds(dueTime), TimeSpan.FromMilliseconds(period))
    {
    }
    /// <summary>
    /// Constructs an AmbientCallbackTimer using the ambient clock and the specified period.
    /// </summary>
    /// <param name="callback">A <see cref="TimerCallback"/> that is called when the time elapses.</param>
    /// <param name="state">The state <see cref="object"/> to pass to the callback.</param>
    /// <param name="dueTime">The number of milliseconds to delay before calling the callback.  <see cref="Timeout.Infinite"/> to prevent the timer from starting.  Zero to start the timer immediately.</param>
    /// <param name="period">The number of milliseconds between callbacks.  <see cref="Timeout.Infinite"/> to disable periodic signaling.</param>
    public AmbientCallbackTimer(TimerCallback callback, object? state, long dueTime, long period)
        : this(_Clock.Local, callback, state, TimeSpan.FromMilliseconds(dueTime), TimeSpan.FromMilliseconds(period))
    {
    }
    /// <summary>
    /// Constructs an AmbientCallbackTimer using the ambient clock and the specified period.
    /// </summary>
    /// <param name="callback">A <see cref="TimerCallback"/> that is called when the time elapses.</param>
    /// <param name="state">The state <see cref="object"/> to pass to the callback.</param>
    /// <param name="dueTime">A <see cref="TimeSpan"/> indicating the number of milliseconds to delay before calling the callback.  <see cref="Timeout.InfiniteTimeSpan"/> to prevent the timer from starting.  Zero to start the timer immediately.</param>
    /// <param name="period">A <see cref="TimeSpan"/> indicating the number of milliseconds between callbacks.  <see cref="Timeout.InfiniteTimeSpan"/> to disable periodic signaling.</param>
    public AmbientCallbackTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        : this(_Clock.Local, callback, state, dueTime, period)
    {
    }
    /// <summary>
    /// Constructs an AmbientCallbackTimer using the ambient clock and the specified period.
    /// </summary>
    /// <param name="clock">The <see cref="IAmbientClock"/> to use to determine when to invoke the callback.</param>
    /// <param name="callback">A <see cref="TimerCallback"/> that is called when the time elapses.</param>
    /// <param name="state">The state <see cref="object"/> to pass to the callback.</param>
    /// <param name="dueTime">A <see cref="TimeSpan"/> indicating the number of milliseconds to delay before calling the callback.  <see cref="Timeout.InfiniteTimeSpan"/> to prevent the timer from starting.  Zero to start the timer immediately.</param>
    /// <param name="period">A <see cref="TimeSpan"/> indicating the number of milliseconds between callbacks.  <see cref="Timeout.InfiniteTimeSpan"/> to disable periodic signaling.</param>
    public AmbientCallbackTimer(IAmbientClock? clock, TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ValidateTime(dueTime, nameof(dueTime));
        ValidateTime(period, nameof(period));

        _callback = callback ?? throw new ArgumentNullException(nameof(callback));
        _state = ReferenceEquals(state, _UseTimerInstanceForStateIndicator) ? this : state;
        _clock = clock;
        // is there a clock?
        if (clock != null)
        {
            _autoReset = (period == Timeout.InfiniteTimeSpan) ? 0 : 1;
            _enabled = (dueTime == Timeout.InfiniteTimeSpan) ? 0 : 1;
            if (_enabled != 0)
            {
                Enable(dueTime, period);
            }
        }
        else // no clock, so just fall through to using a system threading timer
        {
            _timer = new System.Threading.Timer(callback, state, dueTime, period);
        }
    }

    // when there is an ambient clock, events are raised ONLY when the clock changes, and we get notified here every time that happens
    /// <summary>
    /// Receives notification that the ambient clock time was changed.
    /// </summary>
    /// <param name="clock">The <see cref="IAmbientClock"/> whose time was changed.</param>
    /// <param name="oldMicroseconds">The old number of elapsed microseconds.</param>
    /// <param name="newMicroseconds">The new number of elapsed microseconds.</param>
    /// <param name="oldUtcDateTime">The old UTC <see cref="DateTime"/>.</param>
    /// <param name="newUtcDateTime">The new UTC <see cref="DateTime"/>.</param>
    void IAmbientClockTimeChangedNotificationSink.TimeChanged(IAmbientClock clock, long oldMicroseconds, long newMicroseconds, DateTime oldUtcDateTime, DateTime newUtcDateTime)
    {
        if (_clock == null) throw new InvalidOperationException("TimeChanged may only be used with non-system ambient clocks!");
        // the callback may reschedule or disable the timer, so the scheduling state is re-read on every pass rather than cached across the loop
        // caching it would let a callback that re-arms the timer be measured against a stale deadline, which never advances and so never ends
        while (_callback != null && _enabled != 0)
        {
            // was it not time to raise before, but it is now?
            long raiseMicroseconds = _nextRaiseMicroseconds;
            if (raiseMicroseconds <= oldMicroseconds || raiseMicroseconds > newMicroseconds) break;
            long periodMicroseconds = _periodMicroseconds;
            bool autoReset = (_autoReset != 0);
            // should we reset for another period?
            if (autoReset && periodMicroseconds != Timeout.Infinite)
            {
                Interlocked.Add(ref _nextRaiseMicroseconds, periodMicroseconds);
                // we might loop around again and invoke the callback again depending on how much the time changed
            }
            else // we're no longer active, as the period indicates that we shouldn't invoke the callback again
            {
                Disable();
                // _enabled getting set to zero should cause us to break out of the loop, unless the callback reenables us or someone else changes it asynchronously
            }
            _callback.Invoke(_state);
        }
    }
    /// <summary>
    /// Gets the time the callback is next due to be invoked, or null if the timer is not enabled.
    /// </summary>
    long? IAmbientClockScheduledCallbackSource.NextScheduledCallbackMicroseconds => (_enabled != 0) ? _nextRaiseMicroseconds : null;

    /// <summary>
    /// Validates a due time or period against the same limits <see cref="System.Threading.Timer"/> applies.
    /// </summary>
    /// <param name="time">The <see cref="TimeSpan"/> to validate, with <see cref="Timeout.InfiniteTimeSpan"/> always allowed.</param>
    /// <param name="parameterName">The name of the parameter being validated, for the exception.</param>
    private static void ValidateTime(TimeSpan time, string parameterName)
    {
        if (time == Timeout.InfiniteTimeSpan) return;
        long milliseconds = (long)time.TotalMilliseconds;
        if (milliseconds < 0) throw new ArgumentOutOfRangeException(parameterName, "The parameter must not be negative unless it is Infinite!");
        if (milliseconds > MaxSupportedTimeoutMilliseconds) throw new ArgumentOutOfRangeException(parameterName, $"The parameter must not exceed {MaxSupportedTimeoutMilliseconds} milliseconds!");
    }

    private void Disable()
    {
        // this currently only gets called when there is a clock and not a timer
        Debug.Assert(_clock != null && _timer == null);
        // race to disable us--did we win the race?
        if (1 == Interlocked.Exchange(ref _enabled, 0))
        {
            _clock!.DeregisterTimeChangedNotificationSink(this);
            Interlocked.Decrement(ref _TimerCount);
        }
    }
    private void Enable(TimeSpan dueTime, TimeSpan period)
    {
        Interlocked.Increment(ref _TimerCount);
        long nowMicroseconds = _clock!.Microseconds; // this is only called where _clock is not null
#if DEBUG
        IAmbientClock tempClock = _clock;
#endif
        _clock.RegisterTimeChangedNotificationSink(this);
        _periodMicroseconds = TimeSpanUtilities.TimeSpanToMicroseconds(period);
        long microsecondsToNextInvocation = TimeSpanUtilities.TimeSpanToMicroseconds(dueTime);
        _nextRaiseMicroseconds = nowMicroseconds + microsecondsToNextInvocation;
    }

    /// <summary>
    /// Changes the time when the timer will activate, ignoring all previous activations and timing settings.
    /// </summary>
    /// <param name="dueTime">The number of milliseconds before the timer will go off for the first time, with <see cref="Timeout.Infinite"/> meaning that the timer will be disabled.</param>
    /// <param name="period">The number of milliseconds indicating how often the timer will go off after the first activation, with <see cref="Timeout.Infinite"/> meaning that the timer will only go off once.</param>
    /// <returns>true if the timer was successfully updated, otherwise false.</returns>
    public bool Change(int dueTime, int period)
    {
        return Change(TimeSpan.FromMilliseconds(dueTime), TimeSpan.FromMilliseconds(period));
    }
    /// <summary>
    /// Changes the time when the timer will activate, ignoring all previous activations and timing settings.
    /// </summary>
    /// <param name="dueTime">The number of milliseconds before the timer will go off for the first time, with <see cref="Timeout.Infinite"/> meaning that the timer will be disabled.</param>
    /// <param name="period">The number of milliseconds indicating how often the timer will go off after the first activation, with <see cref="Timeout.Infinite"/> meaning that the timer will only go off once.</param>
    /// <returns>true if the timer was successfully updated, otherwise false.</returns>
    public bool Change(long dueTime, long period)
    {
        return Change(TimeSpan.FromMilliseconds(dueTime), TimeSpan.FromMilliseconds(period));
    }
    /// <summary>
    /// Changes the time when the timer will activate, ignoring all previous activations and timing settings.
    /// </summary>
    /// <param name="dueTime">The number of milliseconds before the timer will go off for the first time, with <see cref="Timeout.Infinite"/> meaning that the timer will be disabled.</param>
    /// <param name="period">The number of milliseconds indicating how often the timer will go off after the first activation, with <see cref="Timeout.Infinite"/> meaning that the timer will only go off once.</param>
    /// <returns>true if the timer was successfully updated, otherwise false.</returns>
    [CLSCompliant(false)]
    public bool Change(uint dueTime, uint period)
    {
        return Change(TimeSpan.FromMilliseconds(dueTime), TimeSpan.FromMilliseconds(period));
    }
    /// <summary>
    /// Changes the time when the timer will activate, ignoring all previous activations and timing settings.
    /// </summary>
    /// <param name="dueTime">A <see cref="TimeSpan"/> indicating the amount of time before the timer will go off for the first time, with <see cref="Timeout.InfiniteTimeSpan"/> meaning that the timer will be disabled.</param>
    /// <param name="period">A <see cref="TimeSpan"/> indicating how often the timer will go off after the first activation, with <see cref="Timeout.InfiniteTimeSpan"/> meaning that the timer will only go off once.</param>
    /// <returns>true if the timer was successfully updated, otherwise false.</returns>
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        if (_clock != null)
        {
            ValidateTime(dueTime, nameof(dueTime));
            ValidateTime(period, nameof(period));

            // were we enabled before?
            if (_enabled != 0)
            {
                Disable();
            }
            _autoReset = (period == Timeout.InfiniteTimeSpan) ? 0 : 1;
            // race to enable us--did we win the race?
            int newEnabled = (dueTime == Timeout.InfiniteTimeSpan) ? 0 : 1;
            if (newEnabled != 0 && Interlocked.Exchange(ref _enabled, newEnabled) == 0)
            {
                Enable(dueTime, period);
            }
            return true;
        }
        else
        {
            return _timer!.Change(dueTime, period); // if _clock is null, _timer cannot be!
        }
    }

#region IDisposable Support
    /// <summary>
    /// Disposes of the timer, signaling an optional <see cref="WaitHandle"/> when the disposal is complete (meaning that the callback is not in progress and will not be subsequently called).
    /// </summary>
    /// <param name="waitHandle">The <see cref="WaitHandle"/> to signal when the disposal is complete, or null if no notification is needed.</param>
    /// <returns>true if the disposal was successful and needed, otherwise false.</returns>
    public bool Dispose(WaitHandle waitHandle)
    {
        bool ret = false;
        if (!_disposed)
        {
            if (_clock != null)
            {
                // the system path gets this validation from the timer it forwards to, but the ambient path has to do it here
                if (waitHandle == null) throw new ArgumentNullException(nameof(waitHandle));
                bool enabled = (_enabled != 0);
                Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan); // note that this disables the timer and decrements the timer count if needed
                // since notification when we have an ambient clock service is synchronous, there is no need to wait for full disposal
                WaitHandle.SignalAndWait(waitHandle, _AlwaysSignaled);
                // return whether or not we were already canceled
                ret = enabled;
            }
            else
            {
                ret = _timer!.Dispose(waitHandle);  // if _clock is null, _timer cannot be!
            }
            _disposed = true;
        }
        return ret;
    }

#if NETCOREAPP3_1 || NET5_0_OR_GREATER
    /// <summary>
    /// Asynchronously disposes the instance.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> allowing the caller to control and monitor the asynchronous execution.</returns>
    public async ValueTask DisposeAsync()
    {
        // Perform async cleanup.
        await DisposeAsyncCore();

        // Dispose of unmanaged resources.
        Dispose();
        // Suppress finalization.
#pragma warning disable CA1816      // this is the *recommended* implementation!  see https://docs.microsoft.com/en-us/dotnet/standard/garbage-collection/implementing-disposeasync
        GC.SuppressFinalize(this);
#pragma warning disable CA1816
    }
    private ValueTask DisposeAsyncCore()    // note that this would be protected virtual if this class were not sealed
    {
        if (_timer != null)
        {
            return _timer.DisposeAsync();
        }
        return default;
    }
#endif
    /// <summary>
    /// Disposes of this instance.
    /// </summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            if (_clock != null)
            {
                Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
            else
            {
                _timer!.Dispose();  // if _clock is null, _timer cannot be
            }
            Interlocked.Decrement(ref _TimerCount);
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }

#endregion
}
/// <summary>
/// A sealed class that emulates <see cref="RegisteredWaitHandle"/> but uses the ambient clock if one is registered.
/// </summary>
/// <remarks>
/// <pitch>The ambient-clock counterpart of <see cref="RegisteredWaitHandle"/>, created through <see cref="AmbientThreadPool"/>: wait-handle callbacks whose timeout leg follows virtual time, so timeout paths can be exercised deterministically in tests.</pitch>
/// <pledge><see cref="IAmbientClockTimeChangedNotificationSink"/></pledge>
/// <pledge>Behavior is that of the corresponding <see cref="ThreadPool"/> registration with virtual time substituted for system time on the timeout leg, including which arguments are rejected and with which exception — deliberately stated by reference rather than restated here, so that this type tracks any future change to the framework's behavior instead of contradicting it.  What differs, because it cannot be inferred from the framework: signal-triggered callbacks always come from a real thread-pool wait regardless of clock, while under an ambient clock timeout-triggered callbacks are invoked synchronously on the thread advancing the clock, "safe" registrations run those timeout callbacks in the <see cref="ExecutionContext"/> captured at registration, and any <see cref="ArgumentException.ParamName"/> names this type's own parameter rather than the framework's.  <see cref="Unregister"/> stops both legs.</pledge>
/// <plan>Always registers with the real <see cref="ThreadPool"/> for the signal leg — with an infinite timeout when an ambient clock will handle the timing — and registers as a time-changed sink for the timeout leg, tracking the next callback deadline in microseconds and reporting it through <see cref="IAmbientClockScheduledCallbackSource"/> so a virtual clock can stop there before notifying; the two legs coordinate through an <see cref="Interlocked"/>-updated deadline.  With no ambient clock, the whole object is a thin wrapper over the corresponding <see cref="ThreadPool"/> registration.</plan>
/// </remarks>
#if NET5_0_OR_GREATER
[UnsupportedOSPlatform("browser")]
#endif
public sealed class AmbientRegisteredWaitHandle : IAmbientClockTimeChangedNotificationSink, IAmbientClockScheduledCallbackSource
{
    private static readonly AmbientService<IAmbientClock> _Clock = Ambient.GetService<IAmbientClock>();
    private static readonly ManualResetEvent _ManualResetEvent = new(true);


    private readonly RegisteredWaitHandle _registeredWaitHandle;
    private readonly IAmbientClock? _clock;
    private readonly WaitOrTimerCallback _callback;
    private readonly bool _executeOnlyOnce;
    private readonly object? _state;
    private readonly long _periodMicroseconds;
    private readonly ExecutionContext? _executionContext;
    private long _nextCallbackTimeMicroseconds;

    internal AmbientRegisteredWaitHandle(bool safe, WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, int millisecondTimeoutInterval, bool executeOnlyOnce)
        : this(waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce, safe)
    {
    }
    internal AmbientRegisteredWaitHandle(bool safe, WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, uint millisecondTimeoutInterval, bool executeOnlyOnce)
        : this(waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce, safe)
    {
    }
    internal AmbientRegisteredWaitHandle(bool safe, WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, long millisecondTimeoutInterval, bool executeOnlyOnce)
        : this(waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce, safe)
    {
    }
    internal AmbientRegisteredWaitHandle(bool safe, WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, TimeSpan timeoutInterval, bool executeOnlyOnce)
        : this(waitHandle, callback, state, (long)timeoutInterval.TotalMilliseconds, executeOnlyOnce, safe)
    {
    }
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    private AmbientRegisteredWaitHandle(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, long millisecondTimeoutInterval, bool executeOnlyOnce, bool safe)
    {
        if ((_clock = _Clock.Local) == null)
        {
            _registeredWaitHandle = safe
                ? ThreadPool.RegisterWaitForSingleObject(waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce)
                : ThreadPool.UnsafeRegisterWaitForSingleObject(waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce);
            _callback = (o, b) => { };
        }
        else
        {
            // the system path gets this validation from the ThreadPool registration it forwards to, but the ambient path has to do it here
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            if (millisecondTimeoutInterval < -1) throw new ArgumentOutOfRangeException(nameof(millisecondTimeoutInterval), "The timeout interval must not be negative unless it is Infinite!");
            _callback = callback;
            _state = state;
            _registeredWaitHandle = safe
                ? ThreadPool.RegisterWaitForSingleObject(waitHandle, OnWaitHandleSignaled, null, -1, executeOnlyOnce)
                : ThreadPool.UnsafeRegisterWaitForSingleObject(waitHandle, OnWaitHandleSignaled, null, -1, executeOnlyOnce);
            if (safe)
            {
                _executionContext = ExecutionContext.Capture();
            }
            long timeoutIntervalMicroseconds = millisecondTimeoutInterval * 1000L;
            _nextCallbackTimeMicroseconds = (millisecondTimeoutInterval == Timeout.Infinite) ? Timeout.Infinite : (_clock.Microseconds + timeoutIntervalMicroseconds);
            _periodMicroseconds = executeOnlyOnce ? Timeout.Infinite : timeoutIntervalMicroseconds;
            _executeOnlyOnce = executeOnlyOnce;
            _clock.RegisterTimeChangedNotificationSink(this);
        }
    }

#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    private void OnWaitHandleSignaled(object? state, bool timedOut)
    {
        Debug.Assert(_clock != null);
        // only execute once?
        if (_executeOnlyOnce)
        {
            // disable further signal invocations
            _registeredWaitHandle.Unregister(_ManualResetEvent);
        }
        // no period (ie. this is the only callback)?
        if (_periodMicroseconds == Timeout.Infinite)
        {   // cancel all further timed callbacks
            Interlocked.Exchange(ref _nextCallbackTimeMicroseconds, Timeout.Infinite);
        }
        else
        {   // schedule the next callback
            Interlocked.Exchange(ref _nextCallbackTimeMicroseconds, _clock!.Microseconds + _periodMicroseconds);  // this function should only be called when _clock is not null
        }
        // the wait handle was signaled--we should always call the callback in this case
        _callback(_state, false);

    }
    /// <summary>
    /// Receives notification that the ambient clock time was changed.
    /// </summary>
    /// <param name="clock">The <see cref="IAmbientClock"/> whose time was changed.</param>
    /// <param name="oldMicroseconds">The old number of elapsed microseconds.</param>
    /// <param name="newMicroseconds">The new number of elapsed microseconds.</param>
    /// <param name="oldUtcDateTime">The old UTC <see cref="DateTime"/>.</param>
    /// <param name="newUtcDateTime">The new UTC <see cref="DateTime"/>.</param>
    public void TimeChanged(IAmbientClock clock, long oldMicroseconds, long newMicroseconds, DateTime oldUtcDateTime, DateTime newUtcDateTime)
    {// when there is an ambient clock, events are raised ONLY when the clock changes, and we get notified here every time that happens
        // there should be a clock if we get here
        Debug.Assert(_clock != null);
        // loop until we process all the scheduled callbacks
        while (_nextCallbackTimeMicroseconds != Timeout.Infinite && _nextCallbackTimeMicroseconds > oldMicroseconds && _nextCallbackTimeMicroseconds <= newMicroseconds)
        {
            // should we reset for another period?
            if (_periodMicroseconds != Timeout.Infinite)
            {
                Interlocked.Add(ref _nextCallbackTimeMicroseconds, _periodMicroseconds);
                // we may loop around again in case the event should have been raised more than once
            }
            else
            {
                // this should cause the loop to stop, but only AFTER we invoke the callback
                _nextCallbackTimeMicroseconds = Timeout.Infinite;
            }
            // only execute once?
            if (_executeOnlyOnce)
            {
                // disable further signal invocations
                _registeredWaitHandle.Unregister(_ManualResetEvent);
            }
            if (_executionContext != null)
            {
                // run in the execution context of the constructor
                ExecutionContext.Run(_executionContext, state => _callback(state, true), _state); 
            }
            else
            {
                _callback(_state, true);
            }
        }
    }
    /// <summary>
    /// Gets the time the timeout callback is next due to be invoked, or null if no timed callback is scheduled.
    /// </summary>
    long? IAmbientClockScheduledCallbackSource.NextScheduledCallbackMicroseconds
    {
        get
        {
            long nextCallbackTimeMicroseconds = _nextCallbackTimeMicroseconds;
            return (nextCallbackTimeMicroseconds == Timeout.Infinite) ? null : nextCallbackTimeMicroseconds;
        }
    }
    /// <summary>
    /// Cancels a registered wait operation issued by the <see cref="System.Threading.ThreadPool.RegisterWaitForSingleObject(System.Threading.WaitHandle,System.Threading.WaitOrTimerCallback,object,uint,bool)"/>.
    /// method.
    /// </summary>
    /// <param name="waitObject">The <see cref="System.Threading.WaitHandle"/> to be signaled.</param>
    /// <returns>true if the function succeeds; otherwise, false.</returns>
    public bool Unregister(WaitHandle? waitObject)
    {
        bool ret = _registeredWaitHandle.Unregister(waitObject);
        _clock?.DeregisterTimeChangedNotificationSink(this);
        return ret;
    }
}
/// <summary>
/// A static class that contains ambient replacements for <see cref="ThreadPool"/>.
/// </summary>
/// <remarks>
/// <pitch>Ambient-clock-aware stand-ins for the <see cref="ThreadPool"/> wait registration methods — use these where wait-timeout behavior must be testable under a paused clock.</pitch>
/// <pledge>Each method mirrors its <see cref="ThreadPool"/> namesake's parameters and semantics, returning an <see cref="AmbientRegisteredWaitHandle"/> bound to the ambient clock in effect at the time of the call (system behavior when there is none).</pledge>
/// <plan>Pure construction forwarding to <see cref="AmbientRegisteredWaitHandle"/>; no state of its own.</plan>
/// </remarks>
public static class AmbientThreadPool
{
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a 32-bit signed integer for the time-out in milliseconds.
    /// </summary>
    /// <param name="waitHandle">Registers a delegate to wait for a System.Threading.WaitHandle, specifying a 32-bit signed integer for the time-out in milliseconds.</param>
    /// <param name="callback">The System.Threading.WaitOrTimerCallback delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="millisecondTimeoutInterval">The time-out in milliseconds. If the millisecondsTimeOutInterval parameter is 0 (zero), the function tests the object's state and returns immediately. If millisecondsTimeOutInterval is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The System.Threading.RegisteredWaitHandle that encapsulates the native handle.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    public static AmbientRegisteredWaitHandle RegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, int millisecondTimeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(true, waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce);
    }
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a 32-bit unsigned integer for the time-out in milliseconds.
    /// </summary>
    /// <param name="waitHandle">Registers a delegate to wait for a System.Threading.WaitHandle, specifying a 32-bit signed integer for the time-out in milliseconds.</param>
    /// <param name="callback">The System.Threading.WaitOrTimerCallback delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="millisecondTimeoutInterval">The time-out in milliseconds. If the millisecondsTimeOutInterval parameter is 0 (zero), the function tests the object's state and returns immediately. If millisecondsTimeOutInterval is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The System.Threading.RegisteredWaitHandle that encapsulates the native handle.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    [CLSCompliant(false)]
    public static AmbientRegisteredWaitHandle RegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, uint millisecondTimeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(true, waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce);
    }
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a 64-bit signed integer for the time-out in milliseconds.
    /// </summary>
    /// <param name="waitHandle">Registers a delegate to wait for a System.Threading.WaitHandle, specifying a 32-bit signed integer for the time-out in milliseconds.</param>
    /// <param name="callback">The System.Threading.WaitOrTimerCallback delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="millisecondTimeoutInterval">The time-out in milliseconds. If the millisecondsTimeOutInterval parameter is 0 (zero), the function tests the object's state and returns immediately. If millisecondsTimeOutInterval is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The System.Threading.RegisteredWaitHandle that encapsulates the native handle.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    public static AmbientRegisteredWaitHandle RegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, long millisecondTimeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(true, waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce);
    }
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a <see cref="TimeSpan"/> for the time-out.
    /// </summary>
    /// <param name="waitHandle">Registers a delegate to wait for a System.Threading.WaitHandle, specifying a 32-bit signed integer for the time-out in milliseconds.</param>
    /// <param name="callback">The System.Threading.WaitOrTimerCallback delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="timeoutInterval">The time-out represented by a <see cref="System.TimeSpan"/>. If timeout is 0 (zero), the function tests the object's state and returns immediately. If timeout is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The System.Threading.RegisteredWaitHandle that encapsulates the native handle.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    public static AmbientRegisteredWaitHandle RegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, TimeSpan timeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(true, waitHandle, callback, state, timeoutInterval, executeOnlyOnce);
    }
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a 32-bit signed integer value for the time-out in milliseconds. This method does not propagate the calling stack to the worker thread.
    /// </summary>
    /// <param name="waitHandle">The <see cref="System.Threading.WaitHandle"/> to register. Use a <see cref="System.Threading.WaitHandle"/> other than <see cref="System.Threading.Mutex"/>.</param>
    /// <param name="callback">The delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="millisecondTimeoutInterval">The time-out represented by a System.TimeSpan. If timeout is 0 (zero), the function tests the object's state and returns immediately. If timeout is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The <see cref="System.Threading.RegisteredWaitHandle"/> object that can be used to cancel the registered wait operation.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    public static AmbientRegisteredWaitHandle UnsafeRegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, int millisecondTimeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(false, waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce);
    }
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a 32-bit unsigned integer value for the time-out in milliseconds. This method does not propagate the calling stack to the worker thread.
    /// </summary>
    /// <param name="waitHandle">The <see cref="System.Threading.WaitHandle"/> to register. Use a <see cref="System.Threading.WaitHandle"/> other than <see cref="System.Threading.Mutex"/>.</param>
    /// <param name="callback">The delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="millisecondTimeoutInterval">The time-out represented by a System.TimeSpan. If timeout is 0 (zero), the function tests the object's state and returns immediately. If timeout is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The <see cref="System.Threading.RegisteredWaitHandle"/> object that can be used to cancel the registered wait operation.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    [CLSCompliant(false)]
    public static AmbientRegisteredWaitHandle UnsafeRegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, uint millisecondTimeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(false, waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce);
    }
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a 64-bit signed integer value for the time-out in milliseconds. This method does not propagate the calling stack to the worker thread.
    /// </summary>
    /// <param name="waitHandle">The <see cref="System.Threading.WaitHandle"/> to register. Use a <see cref="System.Threading.WaitHandle"/> other than <see cref="System.Threading.Mutex"/>.</param>
    /// <param name="callback">The delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="millisecondTimeoutInterval">The time-out represented by a System.TimeSpan. If timeout is 0 (zero), the function tests the object's state and returns immediately. If timeout is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The <see cref="System.Threading.RegisteredWaitHandle"/> object that can be used to cancel the registered wait operation.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    public static AmbientRegisteredWaitHandle UnsafeRegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, long millisecondTimeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(false, waitHandle, callback, state, millisecondTimeoutInterval, executeOnlyOnce);
    }
    /// <summary>
    /// Registers a delegate to wait for a <see cref="System.Threading.WaitHandle"/>, specifying a <see cref="System.TimeSpan"/> value for the time-out. This method does not propagate the calling stack to the worker thread.
    /// </summary>
    /// <param name="waitHandle">The <see cref="System.Threading.WaitHandle"/> to register. Use a <see cref="System.Threading.WaitHandle"/> other than <see cref="System.Threading.Mutex"/>.</param>
    /// <param name="callback">The delegate to call when the waitObject parameter is signaled.</param>
    /// <param name="state">The object that is passed to the delegate.</param>
    /// <param name="timeoutInterval">The time-out represented by a <see cref="System.TimeSpan"/>. If timeout is 0 (zero), the function tests the object's state and returns immediately. If timeout is -1, the function's time-out interval never elapses.</param>
    /// <param name="executeOnlyOnce">true to indicate that the thread will no longer wait on the waitObject parameter after the delegate has been called; false to indicate that the timer is reset every time the wait operation completes until the wait is unregistered.</param>
    /// <returns>The <see cref="System.Threading.RegisteredWaitHandle"/> object that can be used to cancel the registered wait operation.</returns>
#if NET5_0_OR_GREATER
    [UnsupportedOSPlatform("browser")]
#endif
    public static AmbientRegisteredWaitHandle UnsafeRegisterWaitForSingleObject(WaitHandle waitHandle, WaitOrTimerCallback callback, object? state, TimeSpan timeoutInterval, bool executeOnlyOnce)
    {
        return new AmbientRegisteredWaitHandle(false, waitHandle, callback, state, timeoutInterval, executeOnlyOnce);
    }
}
