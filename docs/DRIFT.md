# Drift Ledger

Known disagreements between the code and its prose layers (Pitch/Pledge/Plan/Pin/Priority, summaries, comments), plus deferred TODO items. Per the 5P Protocol (`docs/MODULE_DESCRIPTIONS.md`), reconciling drift is a **fix**-category change agreed in prose first; until then it is recorded here so it isn't silently re-discovered or, worse, "corrected" in the wrong direction. Remove an entry in the same change that reconciles it.

_All items surfaced during the initial library-wide documentation pass (2026-07) have been reconciled.  Add new drift below as it is found._

## Likely bugs (code probably wrong)

## Convention violations (project rules)

## Doc-only corrections (summaries/comments wrong; code fine)

## Semantic decisions needed (which side is right is unclear)

- **Decided (2026-11-30, revised 2026-12-01): nothing public exposes platform ticks; every count of time is in microseconds.**  The user ruled that no API may be platform-specific in its units ("that was a bad choice from the beginning"), and then that every value that was in ticks is in microseconds instead ("All of these that were in ticks before should be in microseconds"), so this is no longer an open question: every public count of time is in microseconds (10^6 a second) on every platform, and every exposed frequency or time adjustment is 1,000,000.  That covers the time-valued statistics (`ExecutionTime`, `GetOrAddTimeBasedStatistic`, `IAmbientStatisticsExtensions.TimeBasedFixedFloatingPointAdjustment`), `AmbientClock.Microseconds` (was `Ticks`)/`Elapsed`/`SkipAhead(long)`, `IAmbientClock.Microseconds` (was `Ticks`), the times passed to `IAmbientClockTimeChangedNotificationSink.TimeChanged`, `AmbientStopwatch.GetTimestamp`/`ElapsedMicroseconds` (was `ElapsedTicks`)/`Frequency`, the profiler's `AmbientServiceProfilerAccumulator.TotalMicrosecondsUsed`/`CriticalPathMicrosecondsUsed` (were `TotalStopwatchTicksUsed`/`CriticalPathStopwatchTicksUsed`) and timestamps passed to `IAmbientServiceProfilerNotificationSink.OnSystemSwitched`, and `AmbientBottleneckAccessor.AccessDurationMicroseconds` (was `AccessDurationStopwatchTicks`) and `LimitUsed`.  `Stopwatch.GetTimestamp()` is read only inside `TimeSpanUtilities.SystemMicroseconds`, which converts it exactly at that boundary; a `TimeSpan` handed to the clock is floored to the microsecond.  The summary formula for `AmbientBottleneckUtilizationAlgorithm.Linear`, which divided by `LimitPeriod.Ticks` while the code converted the period to stopwatch ticks, now matches the code, since both sides are in microseconds.  This was a breaking change (renames and unit changes, no forwarders); remove this entry once the release carrying it is out.
