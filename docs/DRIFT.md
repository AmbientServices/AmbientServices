# Drift Ledger

Known disagreements between the code and its prose layers (Pitch/Pledge/Plan/Pin/Priority, summaries, comments), plus deferred TODO items. Per the 5P Protocol (`docs/MODULE_DESCRIPTIONS.md`), reconciling drift is a **fix**-category change agreed in prose first; until then it is recorded here so it isn't silently re-discovered or, worse, "corrected" in the wrong direction. Remove an entry in the same change that reconciles it.

_All items surfaced during the initial library-wide documentation pass (2026-07) have been reconciled.  Add new drift below as it is found._

## Likely bugs (code probably wrong)

## Convention violations (project rules)

## Doc-only corrections (summaries/comments wrong; code fine)

## Semantic decisions needed (which side is right is unclear)

- **Decided (2026-11-30): nothing public exposes platform ticks.**  The user ruled that no API may be platform-specific in its units ("that was a bad choice from the beginning"), so this is no longer an open question: every public tick is a `TimeSpan` tick (100 ns) on every platform and every exposed frequency is `TimeSpan.TicksPerSecond`.  That covers the time-valued statistics (`ExecutionTime`, `GetOrAddTimeBasedStatistic`), `AmbientClock.Ticks`/`Elapsed`/`SkipAhead(long)`, `IAmbientClock.Ticks`, the ticks passed to `IAmbientClockTimeChangedNotificationSink.TimeChanged`, `AmbientStopwatch.GetTimestamp`/`ElapsedTicks`/`Frequency`, the profiler's `AmbientServiceProfilerAccumulator.TotalTicksUsed`/`CriticalPathTicksUsed` (renamed from `...StopwatchTicksUsed`) and timestamps passed to `IAmbientServiceProfilerNotificationSink.OnSystemSwitched`, and `AmbientBottleneckAccessor.AccessDurationTicks` (renamed from `AccessDurationStopwatchTicks`) and `LimitUsed`.  `Stopwatch.GetTimestamp()` is read only inside `TimeSpanUtilities.SystemTicks`, which converts it exactly at that boundary.  The summary formula for `AmbientBottleneckUtilizationAlgorithm.Linear`, which divided by `LimitPeriod.Ticks` while the code converted the period to stopwatch ticks, now matches the code, since both are `TimeSpan` ticks.  This is a breaking change in units; the three renamed properties keep their old names for one release as `[Obsolete]` forwarders that still return platform-dependent Stopwatch ticks (the meaning their names promise), to be removed in the release after; remove this entry with them.
