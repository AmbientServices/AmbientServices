# Drift Ledger

Known disagreements between the code and its prose layers (Pitch/Pledge/Plan/Pin/Priority, summaries, comments), plus deferred TODO items. Per the 5P Protocol (`docs/MODULE_DESCRIPTIONS.md`), reconciling drift is a **fix**-category change agreed in prose first; until then it is recorded here so it isn't silently re-discovered or, worse, "corrected" in the wrong direction. Remove an entry in the same change that reconciles it.

_All items surfaced during the initial library-wide documentation pass (2026-07) have been reconciled.  Add new drift below as it is found._

## Likely bugs (code probably wrong)

## Convention violations (project rules)

## Doc-only corrections (summaries/comments wrong; code fine)

## Semantic decisions needed (which side is right is unclear)

- **Durations still reported in platform-dependent stopwatch ticks outside `IAmbientStatistics`.**  Time-valued statistics are now in `TimeSpan` ticks on every platform, but these public members still carry `Stopwatch.Frequency` ticks (10^7 per second on Windows, 10^9 on Linux and macOS), so a consumer that records them raw gets different units per OS: `AmbientServiceProfilerAccumulator.TotalStopwatchTicksUsed` and `CriticalPathStopwatchTicksUsed` (`Helpers/ServiceProfilerHelpers.cs`; the `TimeUsed` and `CriticalPathTimeUsed` `TimeSpan` views are platform-neutral), `AmbientBottleneckAccessor.AccessDurationStopwatchTicks` and the time-based default of `LimitUsed` (`Services/BottleneckDetector.cs`), and `AmbientClock.Ticks`, `AmbientClock.SkipAhead(long)`, `IAmbientClock.Ticks`, `IAmbientClock.NextScheduledCallbackStopwatchTicks`, `AmbientStopwatch.ElapsedTicks` and `AmbientStopwatch.Frequency` (`Helpers/ClockHelpers.cs`, `Services/Clock.cs`).  They are named and documented as stopwatch ticks, so they are not wrong; whether to add `TimeSpan`-tick (or `TimeSpan`) siblings and deprecate the raw ones is an API decision.  The `Utilization` that `BottleneckDetector.cs` computes is a dimensionless ratio and is the same on every platform, though its summary formula (line 93) divides by `LimitPeriod.Ticks` where the code converts the period to stopwatch ticks first.
