
using System;

namespace AmbientServices;

/// <summary>
/// An interface that abstracts a service profiler notification sink.
/// </summary>
/// <remarks>
/// <pitch>The push side of profiling: implement this to receive every system switch as it happens and accumulate it however you like.  Collectors that build an <see cref="IAmbientServiceProfile"/> are the canonical implementers.</pitch>
/// <pledge>
/// <see cref="OnSystemSwitched"/> is called once per switch, after the switch has been applied.  Each call delivers a complete, self-contained interval: the just-ended system (named by <c>oldSystem</c>, or by <c>revisedOldSystem</c> when supplied) ran from <c>oldSystemStartTimestamp</c> to <c>newSystemStartTimestamp</c>.  Because the ended system's identity travels with the event, a sink can both reconstruct and attribute the interval without retaining any per-context state — which is what lets concurrent forked contexts (which may share an inherited context marker) each be attributed to the system they actually ran, rather than to whichever sibling last wrote a shared slot.
/// Calls may arrive concurrently from multiple call contexts and are not guaranteed to be ordered by timestamp across contexts; implementations must be thread-safe and must not assume arrival order matches chronological order.
/// </pledge>
/// </remarks>
public interface IAmbientServiceProfilerNotificationSink
{
    /// <summary>
    /// Notifies the notification sink that the system has switched.
    /// </summary>
    /// <remarks>
    /// This function will be called whenever the service profiler is told that the currently-processing system has switched.
    /// Note that the previously-executing system may or may not be revised at this time.  
    /// Such revisions can be used to distinguish between processing that resulted in success or failure, or other similar outcomes that the notifier wishes to distinguish.
    /// </remarks>
    /// <param name="newSystemStartTimestamp">The timestamp (in <see cref="TimeSpan"/> ticks, as <see cref="AmbientClock.Ticks"/>) when the new system started.</param>
    /// <param name="newSystem">The identifier for the system that is starting to run.</param>
    /// <param name="oldSystemStartTimestamp">The timestamp (in <see cref="TimeSpan"/> ticks, as <see cref="AmbientClock.Ticks"/>) when the old system started running.</param>
    /// <param name="oldSystem">The identifier for the system that has just finished running, as known to the call context that ran it (forked contexts carry their own correct value rather than a shared one); used to attribute the completed interval.</param>
    /// <param name="revisedOldSystem">An optional revised name for the system that has just finished running that overrides <paramref name="oldSystem"/>, or null if the identifier for the old system does not need revising.</param>
    void OnSystemSwitched(long newSystemStartTimestamp, string newSystem, long oldSystemStartTimestamp, string oldSystem, string? revisedOldSystem = null);
}
/// <summary>
/// An interface that abstracts a service profiler service.
/// </summary>
/// <remarks>
/// <pitch>
/// Cheap, always-on attribution of where a request's time goes across backend systems (databases, caches, remote services, CPU, etc.).  Callers mark which system is executing as they enter and leave it; a paired <see cref="IAmbientServiceProfile"/> turns those marks into a per-system time breakdown.
/// It deliberately does <em>not</em> measure CPU time, allocations, or call counts at finer than system-switch granularity, and it cannot mark two systems active at once within a single call context — that is what its limited, low-overhead model buys.
/// </pitch>
/// <pledge>
/// Within a single call context exactly one system is active at a time: <see cref="SwitchSystem"/> ends the currently-active system and begins the named one, attributing the elapsed interval to the system that just ended; the null or empty system denotes the default (unattributed) system.  The primitive itself performs no enter/exit nesting and two systems are never simultaneously active in one context; <see cref="ScopedSystemSwitch"/> layers stack-style nesting on top by capturing <see cref="CurrentSystem"/> on construction and restoring it on dispose.
/// Concurrency is expressed only by multiple call contexts, each internally sequential; an <see cref="System.Threading.AsyncLocal{T}"/>-style flow carries the active-system state into forked contexts.  The just-ended system may be retroactively renamed via <c>updatedPreviousSystem</c> (for example to fold in a success/failure outcome only known on completion).
/// Registered <see cref="IAmbientServiceProfilerNotificationSink"/> instances are notified on every switch with the identities and start timestamps of both the ending and beginning systems, which fully determine each completed interval and its attribution.
/// </pledge>
/// <priority>
/// 1. Always-on affordability over measurement richness: the point of this service is that it can be left enabled in production, so anything that would make it expensive loses.  That is why it measures no CPU time, allocations, or call counts, and why one call context has exactly one active system — a sibling tracking concurrently-active systems per context would answer more questions, and is rejected because it would need accumulating state on the switch path. (public)
/// 2. Self-contained notifications over a narrow notification surface: every switch tells sinks the identities and start timestamps of both the ending and the beginning system, so each notification fully determines one completed interval and a sink needs no memory of the notifications before it.  The cost is a wider signature than "system X started". (public)
/// </priority>
/// </remarks>
public interface IAmbientServiceProfiler
{
    /// <summary>
    /// Gets the identifier of the system currently active in this call context, or null/empty when the default
    /// (unattributed) system is active.  Used by <see cref="ScopedSystemSwitch"/> to capture and restore the prior
    /// system on dispose so that switch scopes nest correctly.
    /// </summary>
    string? CurrentSystem { get; }
    /// <summary>
    /// Switches the system that is executing in this call context.
    /// </summary>
    /// <param name="system">A string indicating which system is beginning to execute, or null or empty string to indicate that the default system (ie. CPU) is executing.</param>
    /// <param name="updatedPreviousSystem">An optional updated for the previous system in case part of the system identifier couldn't be determined until the execution completed.  For example, if the operation failed, we can retroactively reclassify the time spent in order to properly separately track time spent on successful, timed-out, and failed operations.</param>
    /// <remarks>
    /// The system should be identified using the following form:
    /// MainSystem/[Subsystem Type:]Subsystem/[Subsystem Type:]Subsystem/[Subsystem Type:]Subsystem/[Subsystem Type:]Subsystem...
    /// For example:
    /// DynamoDB/Table:My-table/Partition:342644/Result:Success
    /// S3/Bucket:My-bucket/Prefix:abcdefg/Result:Retry
    /// SQL/Database:My-database/Table:User/Result:Failed
    /// In the analysis pipeline, systems are grouped using the system group transform Regex from the settings.
    /// Any matching Regex match groups found by the regex expression will be concatenated into the transformed string.
    /// To pass the system string through unaltered (as its own group), use null, empty string, or .* as the system group transform string.
    /// For example, to transform the group systems by only the main system, database, bucket, and result, while retaining the prefixes, use the following Regex:
    /// (?:([^:/]+)(?:(/Database:[^:/]*)|(/Bucket:[^:/]*)|(/Result:[^:/]*)|(?:/[^/]*))*)
    /// For example, to transform the group systems by only the main system, database, bucket, and result, without retaining the prefixes, use the following Regex:
    /// (?:([^:/]+)(?:(?:(/)(?:Database:)([^:/]*))|(?:(/)(?:Bucket:)([^:/]*))|(?:(/)(?:Result:)([^:/]*))|(?:/[^/]*))*)
    /// </remarks>
    void SwitchSystem(string? system, string? updatedPreviousSystem = null);
    /// <summary>
    /// Re-baselines the current call context as a freshly-forked context: the active system becomes the default (null)
    /// system starting now, and the interval the context inherited from its parent (the parent's active system, timed
    /// since the parent last switched) is deliberately <em>not</em> recorded.
    /// </summary>
    /// <remarks>
    /// Call this at the start of forked work (after execution has actually crossed onto the forked context, e.g. after
    /// the first <c>await</c>).  A forked <see cref="System.Threading.ExecutionContext"/> inherits the parent's
    /// active-system start timestamp via <see cref="System.Threading.AsyncLocal{T}"/> flow; when many forks share that
    /// inherited start, each one's first <see cref="SwitchSystem"/> would close an interval reaching back to the parent's
    /// start, so the parent's pre-fork time gets charged once per fork and the default group's aggregate (busy) time
    /// balloons.  Unlike <see cref="SwitchSystem"/>, this records no interval — it only discards the inherited start, so
    /// the parent (which keeps its own copy) still accounts for that span exactly once.  No notification sink is called.
    /// </remarks>
    void ResetForkedCallContext();
    /// <summary>
    /// Registers a system switch notification sink with this ambient service profiler.
    /// </summary>
    /// <param name="sink">An <see cref="IAmbientServiceProfilerNotificationSink"/> that will receive notifications when the system is switched.</param>
    /// <returns>true if the registration was successful, false if the specified sink was already registered.</returns>
    bool RegisterSystemSwitchedNotificationSink(IAmbientServiceProfilerNotificationSink sink);
    /// <summary>
    /// Deregisters an access notification sink with this ambient service profiler.
    /// </summary>
    /// <param name="sink">An <see cref="IAmbientServiceProfilerNotificationSink"/> that will receive notifications when the system is switched.</param>
    /// <returns>true if the deregistration was successful, false if the specified sink was not registered.</returns>
    bool DeregisterSystemSwitchedNotificationSink(IAmbientServiceProfilerNotificationSink sink);
#if NET5_0_OR_GREATER
    /// <summary>
    /// Scopes a switch to a specified system to simplify the syntax of tracking system usage when the full system identifier is known up-front.
    /// </summary>
    /// <param name="system">A string indicating which system is beginning to execute, or null or empty string to indicate that the default system (ie. CPU) is executing.</param>
    /// <param name="updatedPreviousSystem">An optional updated for the previous system in case part of the system identifier couldn't be determined until the execution completed.  For example, if the operation failed, we can retroactively reclassify the time spent in order to properly separately track time spent on successful, timed-out, and failed operations.</param>
    /// <returns>A <see cref="ScopedSystemSwitch"/> that should be disposed when usage of the system is finished.</returns>
    ScopedSystemSwitch ScopedSystemSwitch(string? system, string? updatedPreviousSystem = null)
    {
        return new ScopedSystemSwitch(this, system, updatedPreviousSystem);
    }
#endif
}
/// <summary>
/// A disposable scoping class that lets the caller indicate when system usage is complete.
/// </summary>
/// <remarks>
/// <pitch>The ergonomic way to mark a system active for the duration of a <c>using</c> block when the full system identifier is known up front — switch on construction, restore the previously-active system on dispose so the scopes nest.</pitch>
/// <pledge>Construction captures the currently-active system (via <see cref="IAmbientServiceProfiler.CurrentSystem"/>) and calls <see cref="IAmbientServiceProfiler.SwitchSystem"/> with the given system; disposal restores the captured system rather than forcing the default, and replays the scoped system as the revised previous system so the just-ended interval is labeled from the switch event itself rather than from per-context active-system state (which is unreliable when forked call contexts share an inherited context key).  Scopes therefore nest correctly — an inner scope returns control to the enclosing system, not to the default — while the underlying model remains mutually exclusive (one system active at a time).  Opened from the default system (the common leaf case) this restores the default.</pledge>
/// <plan>A thin wrapper that holds the <see cref="IAmbientServiceProfiler"/>, the system it switched to, and the system that was active before it; it captures the previous system and switches on construction, and on disposal switches back to that previous system while passing the scoped system as <c>updatedPreviousSystem</c>.  It stores no timing state of its own.</plan>
/// </remarks>
public sealed class ScopedSystemSwitch : IDisposable
{
    private readonly IAmbientServiceProfiler _profiler;
    private readonly string? _system;
    private readonly string? _previousSystem;

    /// <summary>
    /// Constructs a scoped system switcher.
    /// </summary>
    /// <param name="profiler">The <see cref="IAmbientServiceProfiler"/> to use.</param>
    /// <param name="system">The name of the system that will execute during the scope.</param>
    /// <param name="updatedPreviousSystem">An update to the previously-running system in case the full name was not known at the beginning of its execution.</param>
    /// <exception cref="ArgumentNullException"><paramref name="profiler"/> is null.</exception>
    public ScopedSystemSwitch(IAmbientServiceProfiler profiler, string? system, string? updatedPreviousSystem = null)
    {
        if (profiler == null) throw new ArgumentNullException(nameof(profiler));
        _profiler = profiler;
        _system = system;
        // capture the system active before this scope so disposal can restore it, allowing scopes to nest
        _previousSystem = profiler.CurrentSystem;
        profiler.SwitchSystem(system, updatedPreviousSystem);
    }
    /// <summary>
    /// Disposes of the instance, restoring the system that was active when the scope was constructed.
    /// </summary>
    public void Dispose()
    {
        // Restore the previously-active system (so scopes nest) and replay the system we opened as the revised
        // previous system so the collector attributes this scope's interval from the self-contained switch event
        // instead of the per-context active-system map, which last-writer-wins across fan-out children that share
        // an inherited call-context key.
        _profiler.SwitchSystem(_previousSystem, _system);
    }
}
