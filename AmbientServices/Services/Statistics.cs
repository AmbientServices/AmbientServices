using System;
using System.Collections.Generic;
using System.Linq;

namespace AmbientServices;

#pragma warning disable CA1510
/// <summary>
/// An interface to create and manage system statistics, which provide long-lived high-performance tracking of accumulated, minimum, maximum, or raw samples.
/// Statistics can be used to track memory allocated, time waited, minimum or maximum sizes or times, request processing time, cache hit and misses, etc.
/// Ratios of two statistics can be used to track things like average sizes or times, events per second, bytes per second, hit ratios, etc.
/// All time-valued statistics hold raw samples in <see cref="TimeSpan"/> ticks (100 nanoseconds) with a <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> of <see cref="TimeSpan.TicksPerSecond"/>, on every platform, so their adjusted values are seconds.
/// </summary>
/// <remarks>
/// <pitch>
/// The registry answering "how well are the various systems functioning under how much load?" — long-lived, high-performance named counters (accumulated, minimum, maximum, or raw) that are cheap enough to update on every operation, plus ratio descriptors that tell downstream aggregators which pairs of counters make meaningful charts (hit ratios, requests per second, average sizes).
/// It holds only the current raw value of each statistic — sampling over time, graphing, and cross-system roll-up are left to whatever system reads it.
/// </pitch>
/// <pledge>
/// Statistics are identified by dash-delimited IDs and live until removed: a get-or-add call returns the already-registered statistic for an ID unless replacement is explicitly requested, so independent components can safely share a statistic by agreeing on its ID.  Disposing a returned statistic deregisters it; removal and disposal stop reporting but never invalidate outstanding references.
/// Each statistic carries immutable metadata (name, description, units, fixed-floating-point adjustment, aggregation preferences, missing-sample handling) that tells consumers how to display and aggregate its samples; only the sample value itself changes after creation.
/// Time-valued statistics (the built-in execution-time statistic and every statistic from <see cref="GetOrAddTimeBasedStatistic"/>) have one unit on every platform: raw samples are <see cref="TimeSpan"/> ticks and the adjustment is <see cref="TimeSpan.TicksPerSecond"/> (see <see cref="IAmbientStatisticsExtensions.TimeBasedFixedFloatingPointAdjustment"/>), never the platform-dependent <see cref="System.Diagnostics.Stopwatch.Frequency"/>, so samples recorded on different operating systems are comparable as they are.
/// A built-in execution-time statistic always exists, cannot be removed, and serves as the standard denominator for rate ratios.  Ratio statistics are pure descriptors — they carry no samples of their own and must be computed from their numerator/denominator statistics after aggregation.
/// All operations are thread-safe and safe to call from any call context.
/// </pledge>
/// <priority>
/// 1. Correct aggregation across servers over convenience at the reporting site: ratios are published as descriptors naming a numerator and a denominator rather than as pre-computed values, so consumers compute them *after* aggregating raw samples, where every sample carries equal weight.  A sibling exposing a ready-made hit-ratio gauge would be markedly easier to consume; it is rejected because averaging pre-computed ratios overweights barely-loaded servers, and that error is invisible in the resulting chart. (public)
/// 2. Update cost over read richness: only the current raw value of each statistic is held, with sampling over time, graphing, and roll-up left to whoever reads it, so that updating one stays cheap enough to do on every operation.  The cost is that this interface can answer "what is it now" and nothing whatsoever about history. (public)
/// </priority>
/// </remarks>
public interface IAmbientStatistics
{
    /// <summary>
    /// Gets the built-in execution time statistic, whose raw value is the number of <see cref="TimeSpan"/> ticks elapsed since the statistics system started, with a <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> of <see cref="TimeSpan.TicksPerSecond"/> on every platform.
    /// </summary>
    public IAmbientStatisticReader ExecutionTime { get; }
    /// <summary>
    /// Gets a <see cref="IDictionary{TKey, TValue}"/> with all the statistics.
    /// </summary>
    IDictionary<string, IAmbientStatisticReader> Statistics { get; }
    /// <summary>
    /// Gets a <see cref="IDictionary{TKey, TValue}"/> with all the ratio statistics.
    /// </summary>
    IDictionary<string, IAmbientRatioStatistic> RatioStatistics { get; }
    /// <summary>
    /// Finds the specified statistic.
    /// </summary>
    /// <returns>A <see cref="IAmbientStatisticReader"/> the caller can use to read the statistic, or null if there is no statistic with the specified ID.</returns>
    IAmbientStatisticReader? ReadStatistic(string id);
    /// <summary>
    /// Adds or updates a time-based statistic with the specified identifier, description, and properties.
    /// Time-based statistics are always in seconds: raw samples are <see cref="TimeSpan"/> ticks (100 nanoseconds, as in <see cref="TimeSpan.Ticks"/>) and the <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> is <see cref="TimeSpan.TicksPerSecond"/>, on every platform.
    /// Update them with <see cref="TimeSpan"/> ticks (for example <c>statistic.AddRaw(stopwatch.Elapsed.Ticks)</c>), such as <see cref="AmbientStopwatch.ElapsedTicks"/> or a difference of <see cref="AmbientClock.Ticks"/> (both <see cref="TimeSpan"/> ticks on every platform), never with raw <see cref="System.Diagnostics.Stopwatch"/> ticks, whose frequency varies by platform.
    /// </summary>
    /// <param name="type">The <see cref="AmbientStatisticType"/> for the statistic.</param>
    /// <param name="id">A dash-delimited identifier for the statistic.</param>
    /// <param name="name">A name for the statistic, presumably to use as a chart title.</param>
    /// <param name="description">A human-readable description for the statistic.</param>
    /// <param name="replaceIfAlreadyExists">true to use a new statistic even if one already exists, false to return an existing statistic if one already exists.  Default is false.</param>
    /// <param name="initialValue">The initial value for the statistic, in <see cref="TimeSpan"/> ticks, if it is created.</param>
    /// <param name="minimumValue">An optional value indicating the minimum possible value, in <see cref="TimeSpan"/> ticks, if applicable.</param>
    /// <param name="maximumValue">An optional value indicating the maximum possible value, in <see cref="TimeSpan"/> ticks, if applicable.</param>
    /// <param name="temporalAggregationTypes">A set of <see cref="AggregationTypes"/> indicating how this statistic should be aggregated over time.</param>
    /// <param name="spatialAggregationTypes">A set of <see cref="AggregationTypes"/> indicating how this statistic should be aggregated across systems.</param>
    /// <param name="preferredTemporalAggregationType">A single <see cref="AggregationTypes"/> indicating the default way this statistic should be aggregated over time.</param>
    /// <param name="preferredSpatialAggregationType">A single <see cref="AggregationTypes"/> indicating the default way this statistic should be aggregated across systems.</param>
    /// <param name="missingSampleHandling">A <see cref="MissingSampleHandling"/> indicating how clients should treat missing samples from this statistic.</param>
    /// <returns>An <see cref="IAmbientStatistic"/> the caller can use to update the statistic samples.</returns>
    IAmbientStatistic GetOrAddTimeBasedStatistic(AmbientStatisticType type, string id, string name, string description, bool replaceIfAlreadyExists = false
        , long initialValue = 0, long? minimumValue = null, long? maximumValue = null
        , AggregationTypes temporalAggregationTypes = AggregationTypes.None
        , AggregationTypes spatialAggregationTypes = AggregationTypes.None
        , AggregationTypes preferredTemporalAggregationType = AggregationTypes.None
        , AggregationTypes preferredSpatialAggregationType = AggregationTypes.None
        , MissingSampleHandling missingSampleHandling = MissingSampleHandling.LinearEstimation
        );
    /// <summary>
    /// Adds or updates a statistic with the specified identifier, description, and properties.
    /// </summary>
    /// <param name="type">The <see cref="AmbientStatisticType"/> for the statistic.</param>
    /// <param name="id">A dash-delimited identifier for the statistic.</param>
    /// <param name="name">A name for the statistic, presumably to use as a chart title.</param>
    /// <param name="description">A human-readable description for the statistic.</param>
    /// <param name="replaceIfAlreadyExists">true to use a new statistic even if one already exists, false to return an existing statistic if one already exists.  Default is false.</param>
    /// <param name="initialValue">The initial value for the statistic, if it is created.</param>
    /// <param name="minimumValue">An optional value indicating the minimum possible value, if applicable.</param>
    /// <param name="maximumValue">An optional value indicating the maximum possible value, if applicable.</param>
    /// <param name="units">An optional string describing the units of the statistic (after the decimal point is adjusted by <paramref name="fixedFloatingPointAdjustment"/>).  Lower-cased, not an abbreviation.</param>
    /// <param name="fixedFloatingPointAdjustment">An optional value to divide raw samples by to get the floating-point display value in the units specified by <paramref name="units"/>.  Defaults to 1.0.</param>
    /// <param name="temporalAggregationTypes">A set of <see cref="AggregationTypes"/> indicating how this statistic should be aggregated over time.</param>
    /// <param name="spatialAggregationTypes">A set of <see cref="AggregationTypes"/> indicating how this statistic should be aggregated across systems.</param>
    /// <param name="preferredTemporalAggregationType">A single <see cref="AggregationTypes"/> indicating the default way this statistic should be aggregated over time.</param>
    /// <param name="preferredSpatialAggregationType">A single <see cref="AggregationTypes"/> indicating the default way this statistic should be aggregated across systems.</param>
    /// <param name="missingSampleHandling">A <see cref="MissingSampleHandling"/> indicating how clients should treat missing samples from this statistic.</param>
    /// <returns>An <see cref="IAmbientStatistic"/> the caller can use to update the statistic samples.</returns>
    IAmbientStatistic GetOrAddStatistic(AmbientStatisticType type, string id, string name, string description, bool replaceIfAlreadyExists = false
        , long initialValue = 0, long? minimumValue = null, long? maximumValue = null
        , string? units = null, double fixedFloatingPointAdjustment = 1.0
        , AggregationTypes temporalAggregationTypes = AggregationTypes.None
        , AggregationTypes spatialAggregationTypes = AggregationTypes.None
        , AggregationTypes preferredTemporalAggregationType = AggregationTypes.None
        , AggregationTypes preferredSpatialAggregationType = AggregationTypes.None
        , MissingSampleHandling missingSampleHandling = MissingSampleHandling.LinearEstimation
        );
    /// <summary>
    /// Removes the specified statistic if it exists.
    /// </summary>
    /// <returns>Whether or not the statistic was successfully removed.</returns>
    /// <remarks>
    /// Note that the ExecutionTime statistic cannot be removed and will return false from this function.
    /// </remarks>
    bool RemoveStatistic(string id);
    /// <summary>
    /// Adds or updates a ratio statistic with the specified identifier, description, and statistics.
    /// </summary>
    /// <param name="id">A dash-delimited identifier for the statistic.</param>
    /// <param name="name">A name for the statistic, presumably to use as a chart title.</param>
    /// <param name="description">A human-readable description for the statistic.</param>
    /// <param name="replaceIfAlreadyExists">true to use a new statistic even if one already exists, false to return an existing statistic if one already exists.  Default is false.</param>
    /// <param name="units">An optional string describing the units of the statistic (after the decimal point is adjusted by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> for both the numerator and denominator).  Lower-cased, not an abbreviation.  If not specified, will be derived from the numerator and denominator units.</param>
    /// <param name="numeratorStatistic">The ID of the numerator statistic.  The constant 1 will be used if null.</param>
    /// <param name="numeratorDelta">Whether or not the numerator should be the difference over time.</param>
    /// <param name="denominatorStatistic">The ID of the denominator statistic.  The constant 1 will be used if null.</param>
    /// <param name="denominatorDelta">Whether or not the denominator should be the difference over time.</param>
    /// <returns>An <see cref="IAmbientRatioStatistic"/> the caller can use to access the ratio statistic data.</returns>
    IAmbientRatioStatistic GetOrAddRatioStatistic(string id, string name, string description, bool replaceIfAlreadyExists = false, string? units = null
        , string? numeratorStatistic = null, bool numeratorDelta = true
        , string? denominatorStatistic = null, bool denominatorDelta = true
        );
    /// <summary>
    /// Removes the specified ratio statistic if it exists.
    /// </summary>
    /// <returns>Whether or not the ratio statistic was successfully removed.</returns>
    bool RemoveRatioStatistic(string id);
}
/// <summary>
/// An enumeration of the types of statistics that can be collected.
/// </summary>
public enum AmbientStatisticType
{
    /// <summary>
    /// A raw statistic is one that is not cumulative, that usually uses <see cref="IAmbientStatistic.SetRawValue"/> for updates, but may also use <see cref="IAmbientStatistic.IncrementRaw"/> and <see cref="IAmbientStatistic.DecrementRaw"/> to dynamically keep track of a count such as pending operations.
    /// </summary>
    Raw,
    /// <summary>
    /// A cumulative statistic is one that is added to over time, using <see cref="IAmbientStatistic.IncrementRaw"/> or <see cref="IAmbientStatistic.AddRaw"/> for updates.
    /// </summary>
    Cumulative,
    /// <summary>
    /// A min statistic is one that always uses <see cref="IAmbientStatistic.SetRawMin"/> for updates.
    /// </summary>
    Min,
    /// <summary>
    /// A min statistic is one that always uses <see cref="IAmbientStatistic.SetRawMax"/> for updates.
    /// </summary>
    Max,
}
/// <summary>
/// An enumeration of ways to aggregate statistic data.
/// </summary>
[Flags]
public enum AggregationTypes
{
    /// <summary>
    /// Since not aggregating doesn't ever make sense, we use this as the default value to do aggregation based on the <see cref="AmbientStatisticType"/>.
    /// See remarks for details about temporal and spatial aggregation defaults for each type.
    /// </summary>
    /// <remarks>
    /// For <see cref="AmbientStatisticType.Raw"/>, temporal aggregation is <see cref="Average"/> and spatial aggregation is <see cref="Average"/>.
    /// For <see cref="AmbientStatisticType.Cumulative"/>, temporal aggregation is <see cref="MostRecent"/> and spatial aggregation is <see cref="Sum"/> (the <see cref="AggregationProfile.Count"/> profile; before profiles it was <see cref="Average"/>).
    /// For <see cref="AmbientStatisticType.Min"/>, temporal aggregation is <see cref="Min"/> and spatial aggregation is <see cref="Min"/>.
    /// For <see cref="AmbientStatisticType.Max"/>, temporal aggregation is <see cref="Max"/> and spatial aggregation is <see cref="Max"/>.
    /// </remarks>
    None = 0,
    /// <summary>
    /// The aggregation should sum the values.  This type of aggregation would be useful for statistics that count items or an amount of processing but doesn't count cumulatively.
    /// Such statistics are not recommended unless the available graphing system can't display the change in time for a cumulative counter.
    /// </summary>
    Sum = 1,
    /// <summary>
    /// The aggregation should average the values.  Statistics that use <see cref="IAmbientStatistic.SetRawValue"/> might use this type of aggregation.
    /// </summary>
    Average = 2,
    /// <summary>
    /// The aggregation should take the least of the values.  Statistics that use <see cref="IAmbientStatistic.SetRawMin"/> would likely use this type of aggregation.
    /// </summary>
    Min = 4,
    /// <summary>
    /// The aggregation should take the greatest of the values.  Statistics that use <see cref="IAmbientStatistic.SetRawMax"/> would likely use this type of aggregation.
    /// </summary>
    Max = 8,
    /// <summary>
    /// The aggregation should take the most recent value.  Statistics that use <see cref="IAmbientStatistic.SetRawValue"/>, <see cref="IAmbientStatistic.IncrementRaw"/> or <see cref="IAmbientStatistic.AddRaw"/> might use this type of aggregation.
    /// For spatial aggregation, this would only be useful if every system is reporting some value from a shared external system.
    /// </summary>
    MostRecent = 16,
}
/// <summary>
/// An enumeration indicating how missing (null) samples should be handled, usually on the client side (perhaps on the server side if the server is generating higher-level statistics).
/// </summary>
public enum MissingSampleHandling
{ 
    /// <summary>
    /// When samples get missed, the missing samples should just be ignored.  This is useful when you want to see missing samples as gaps in graphs.
    /// </summary>
    Skip,
    /// <summary>
    /// When samples get missed, the missing samples should be filled in with zeros.
    /// </summary>
    Zero,
    /// <summary>
    /// When samples get missed, the missing values should be filled in using linear estimation.  This is the default type of missing sample handling.
    /// </summary>
    LinearEstimation,
    /// <summary>
    /// When samples get missed, the missing values should be filled in using exponential estimation.
    /// </summary>
    ExponentialEstimation,
    /// <summary>
    /// When samples get missed, the missing values should be filled in using logarithmic estimation.
    /// </summary>
    LogarithmicEstimation,
}
/// <summary>
/// An interface that gives read access to a single statistic.
/// Note that many user-facing statistics will naturally be a ratio of the samples of two statistics or the changes in those samples over time.
/// </summary>
/// <remarks>
/// <pitch>The read side of one statistic: the current raw sample plus the immutable metadata a consumer needs to display it (name, units, adjustment) and to aggregate samples of it correctly over time and across systems.</pitch>
/// <pledge>
/// Everything except <see cref="CurrentRawValue"/> is immutable for the life of the statistic.  <see cref="CurrentRawValue"/> is a thread-safe point-in-time snapshot of the raw integer sample; readers convert raw samples to display values by dividing by <see cref="FixedFloatingPointAdjustment"/>, and the name, description, and units all describe the adjusted value, not the raw one.
/// The aggregation-type and missing-sample-handling properties are advice to consumers, not behavior of this object — the statistic itself never aggregates or interpolates.
/// The preferred pair names at most one <see cref="AggregationProfile"/> for the statistic's type (see <see cref="AggregationProfiles"/>), which consumers should prefer to the separate preferences, since it also fixes the order the two aggregations are applied in.
/// </pledge>
/// </remarks>
public interface IAmbientStatisticReader
{
    /// <summary>
    /// Gets the <see cref="IAmbientStatistics"/> this statistic belongs to.
    /// </summary>
    IAmbientStatistics StatisticsSet { get; }
    /// <summary>
    /// Gets the <see cref="AmbientStatisticType"/> for the statistic.  Immutable.
    /// </summary>
    AmbientStatisticType StatisticType { get; }
    /// <summary>
    /// Gets the identifier for the statistic.
    /// The identifier should be a dash-delimited path identifying the data.  Immutable.
    /// </summary>
    string Id { get; }
    /// <summary>
    /// Gets a human-readable name, presumably for the chart title.  Should describe the adjusted values, not the raw values.  Immutable.
    /// </summary>
    string Name { get; }
    /// <summary>
    /// Gets a human-readable description of this statistic.  Should describe the adjusted values, not the raw values.  Immutable.
    /// </summary>
    string Description { get; }
    /// <summary>
    /// Gets the current statistic sample value.  Thread-safe, possibly interlocked.
    /// </summary>
    long CurrentRawValue { get; }
    /// <summary>
    /// The expected minimum value, if any.  Null if there is no expected minimum.  Immutable.
    /// </summary>
    long? ExpectedMinimumRawValue { get; }
    /// <summary>
    /// The expected maximum value, if any.  Null if there is no expected maximum.  Immutable.
    /// </summary>
    long? ExpectedMaximumRawValue { get; }
    /// <summary>
    /// Gets an optional human-readable units name, presumably for the y-axis of the chart.  
    /// Assumes that the numbers in the axis have already been divided by <see cref="FixedFloatingPointAdjustment"/>.
    /// Immutable.
    /// </summary>
    string? AdjustedUnits { get; }
    /// <summary>
    /// The number used to divide <see cref="CurrentRawValue"/> to adjust the integer sample into a floating point number in the specified units (1.0 if not applicable).
    /// Immutable.
    /// </summary>
    double FixedFloatingPointAdjustment { get; }
    /// <summary>
    /// The types of aggregation that should be used when aggregating samples over time.
    /// Immutable.
    /// </summary>
    AggregationTypes TemporalAggregationTypes { get; }
    /// <summary>
    /// The types of aggregation that should be used when aggregating samples from different systems.
    /// Immutable.
    /// </summary>
    AggregationTypes SpatialAggregationTypes { get; }
    /// <summary>
    /// The type of aggregation that should be used when aggregating samples over time and only one aggregation can be kept.
    /// Immutable.
    /// </summary>
    AggregationTypes PreferredTemporalAggregationType { get; }
    /// <summary>
    /// The type of aggregation that should be used when aggregating samples from different systems and only one aggregation can be kept.
    /// Immutable.
    /// </summary>
    AggregationTypes PreferredSpatialAggregationType { get; }
    /// <summary>
    /// How missing samples should be handled.
    /// Immutable.
    /// </summary>
    MissingSampleHandling MissingSampleHandling { get; }
#if !NETSTANDARD2_0
    /// <summary>
    /// The predefined combination of aggregations this statistic's preferences report (see <see cref="AggregationProfiles"/>), or <see cref="AggregationProfile.None"/> when they report none.
    /// Immutable.  On .NET Standard 2.0, which has no default interface members, use <see cref="AggregationProfiles.Of(IAmbientStatisticReader)"/>.
    /// </summary>
    AggregationProfile AggregationProfile => AggregationProfiles.Of(this);
#endif
}
/// <summary>
/// An interface that gives write access to a single statistic.
/// Implementations are disposable, but should not throw exceptions if methods are called after disposal.
/// Disposability is meant to stop reporting results.
/// </summary>
/// <remarks>
/// <pitch>The write side of one statistic: atomic raw-sample updates cheap enough to call on every operation, in whichever style (set, add, increment/decrement, min, max) matches the statistic's type.</pitch>
/// <pledge><see cref="IAmbientStatisticReader"/></pledge>
/// <pledge>
/// All updates are atomic and thread-safe, and concurrent updates never lose each other's effects (min/max updates only ever move the value in their own direction).  The update style should match the declared <see cref="AmbientStatisticType"/> — the interface does not enforce this, but consumers aggregate based on the type, so mismatched updates produce misleading aggregations.
/// Disposal deregisters the statistic from its <see cref="IAmbientStatistics"/> to stop reporting; calling any member after disposal must not throw.
/// </pledge>
/// </remarks>
public interface IAmbientStatistic : IAmbientStatisticReader, IDisposable
{
    /// <summary>
    /// Increments the raw statistic sample value.  This value is not adjusted by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/>.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <returns>The incremented sample value.</returns>
    long IncrementRaw();
    /// <summary>
    /// Decrements the raw statistic sample value.  This value is not adjusted by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/>.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <returns>The decremented sample value.</returns>
    long DecrementRaw();
    /// <summary>
    /// Adds to the raw statistic sample value.  This value is not adjusted by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/>.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <param name="addend">The amount to add to the statistic sample value.</param>
    /// <returns>The new sample value.</returns>
    long AddRaw(long addend);
    /// <summary>
    /// Sets the raw integer statistic sample value.  This value is not adjusted by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/>.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <param name="newValue">The new value to use.</param>
    void SetRawValue(long newValue);
    /// <summary>
    /// Sets the raw statistic sample minimum value.  This value is not adjusted by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/>.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <param name="newPossibleMinValue">A value which will be the new sample value if it is smaller than the current sample value.</param>
    /// <returns>The new sample value.</returns>
    long SetRawMin(long newPossibleMinValue);
    /// <summary>
    /// Sets the raw statistic sample maximum value.  This value is not adjusted by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/>.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <param name="newPossibleMaxValue">A value which will be the new sample value if it is larger than the current sample value.</param>
    /// <returns>The new sample value.</returns>
    long SetRawMax(long newPossibleMaxValue);
}
/// <summary>
/// An interface that indicates that a useful statistic exists that is the ratio of two other statistics or the change over time of those statistics.
/// These statistics should not be recorded independently, but should be recorded as a ratio of the two specified statistics, and can be applied after spatial and/or temporal aggregation.
/// Using ratio statistics instead of computing the ratio on the server prevents the need to send the raw data to the client, and avoids issues often caused by servers spinning up or down throwing off statistics.
/// For example, if a statistic for the average request processing time is computed on the server, aggregating that ratio across servers results in the server spinning up or down and handling a tiny fraction of requests to have the same weight as all the requests handled by fully-engaged servers.
/// Using ratio statistics to compute the ratios on the aggregated raw data weights all the requests equally, whereas using computing the average time on each server weights requests on servers processing only a few requests more heavily.
/// Implementations are disposable, but should not throw exceptions if methods are called after disposal.
/// Disposability is meant to stop reporting results.
/// </summary>
/// <remarks>
/// <pitch>A declaration that a useful user-facing value is the ratio of two statistics (or of their changes over time) — so aggregators can compute hit ratios, rates, and averages from raw data after aggregation, where the math weights every sample equally, instead of averaging pre-computed ratios that overweight barely-loaded servers.</pitch>
/// <pledge>
/// A pure descriptor: it carries no samples and performs no computation — consumers resolve the numerator and denominator statistics by ID from the owning <see cref="IAmbientStatistics"/> and compute the ratio after any spatial and/or temporal aggregation, using the raw value or its delta over time as each side's flag indicates and the constant 1 for a null side.
/// All properties are immutable; disposal deregisters the descriptor and must not throw afterwards.
/// </pledge>
/// </remarks>
public interface IAmbientRatioStatistic : IDisposable
{
    /// <summary>
    /// Gets the <see cref="IAmbientStatistics"/> this statistic belongs to.
    /// </summary>
    IAmbientStatistics StatisticsSet { get; }
    /// <summary>
    /// Gets the identifier for the statistic.
    /// The identifier should be a dash-delimited path identifying the data.  Immutable.
    /// </summary>
    string Id { get; }
    /// <summary>
    /// Gets a human-readable name, presumably for the chart title.  Should describe the adjusted values, not the raw values.  Immutable.
    /// </summary>
    string Name { get; }
    /// <summary>
    /// Gets a human-readable description of this statistic.  Should describe the adjusted values, not the raw values.  Immutable.
    /// </summary>
    string Description { get; }
    /// <summary>
    /// Gets an optional human-readable units name, presumably for the y-axis of the chart.  
    /// Immutable.
    /// </summary>
    string? AdjustedUnits { get; }
    /// <summary>
    /// Gets the ID of the numerator statistic.  Use the constant 1 (and ignore <see cref="NumeratorDelta"/>) if null.  Immutable.
    /// </summary>
    string? NumeratorStatisticId { get; }
    /// <summary>
    /// The numerator should be the change in the numerator statistic over time rather than the raw value.  Immutable.
    /// </summary>
    bool NumeratorDelta { get; }
    /// <summary>
    /// Gets the ID of the denominator statistic, often the built-in "ExecutionTime" statistic.  Use 1 (and ignore <see cref="NumeratorDelta"/>) if null.  Immutable.
    /// </summary>
    string? DenominatorStatisticId { get; }
    /// <summary>
    /// The denominator should be the change in the numerator statistic over time rather than the raw value.  Immutable.
    /// </summary>
    bool DenominatorDelta { get; }
}

/// <summary>
/// A class that contains extension methods for various statistics interfaces that add functions to aggregate statistic samples.
/// </summary>
/// <remarks>
/// <pitch>The client-side math for statistics: set adjusted (display-unit) values without hand-multiplying by the fixed-floating-point adjustment, and aggregate sample sets using a statistic's preferred (or type-default) aggregation.</pitch>
/// <pledge>
/// Adjusted-value setters convert display units to raw samples using the statistic's own adjustment factor and are as thread-safe as the underlying raw setter.
/// Aggregation treats a <see cref="AggregationTypes.None"/> preference as "use the default for the statistic's type"; Sum clips at <see cref="long.MaxValue"/> rather than overflowing, Average rounds to the nearest integer, Sum/Average/Min/Max skip null samples (aggregating to null only when every sample is null), and MostRecent takes the literal last sample, null or not.  Callers wanting missing samples filled in should apply <see cref="MissingSampleHandlingExtensions.HandleMissingSamples"/> first.  Only a single aggregation flag is honored per call.
/// A statistic added with an <see cref="AggregationProfile"/> gets the aggregation sets and preferences <see cref="AggregationProfiles.ReportedFor"/> gives, so its preferences report that profile; a profile its type may not have is refused.
/// A cumulative statistic's default spatial aggregation is <see cref="AggregationTypes.Sum"/> (its <see cref="AggregationProfile.Count"/> profile), changed from <see cref="AggregationTypes.Average"/>, so a fleet's running totals add up.
/// </pledge>
/// </remarks>
public static class IAmbientStatisticsExtensions
{
    /// <summary>
    /// The <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> of every time-valued statistic: <see cref="TimeSpan.TicksPerSecond"/> (10,000,000), because raw time samples are <see cref="TimeSpan"/> ticks on every platform.
    /// </summary>
    public const double TimeBasedFixedFloatingPointAdjustment = TimeSpan.TicksPerSecond;
    /// <summary>
    /// Sets the statistic sample value in the units specified by <see cref="IAmbientStatisticReader.AdjustedUnits"/>, adjusting it by dividing by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> in the process.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <param name="statistic">The <see cref="IAmbientStatistic"/> whose value should be set.</param>
    /// <param name="newValue">The new value to use.</param>
    public static void SetValue(this IAmbientStatistic statistic, long newValue)
    {
        if (statistic == null) throw new ArgumentNullException(nameof(statistic));
        statistic.SetRawValue((long)(newValue * statistic.FixedFloatingPointAdjustment));
    }
    /// <summary>
    /// Sets the statistic sample value in the units specified by <see cref="IAmbientStatisticReader.AdjustedUnits"/>, adjusting it by dividing by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> in the process.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <param name="statistic">The <see cref="IAmbientStatistic"/> whose value should be set.</param>
    /// <param name="newValue">The new value to use.</param>
    public static void SetValue(this IAmbientStatistic statistic, float newValue)
    {
        if (statistic == null) throw new ArgumentNullException(nameof(statistic));
        statistic.SetRawValue((long)(newValue * statistic.FixedFloatingPointAdjustment));
    }
    /// <summary>
    /// Sets the statistic sample value in the units specified by <see cref="IAmbientStatisticReader.AdjustedUnits"/>, adjusting it by dividing by <see cref="IAmbientStatisticReader.FixedFloatingPointAdjustment"/> in the process.  Thread-safe, possibly interlocked.
    /// </summary>
    /// <param name="statistic">The <see cref="IAmbientStatistic"/> whose value should be set.</param>
    /// <param name="newValue">The new value to use.</param>
    public static void SetValue(this IAmbientStatistic statistic, double newValue)
    {
        if (statistic == null) throw new ArgumentNullException(nameof(statistic));
        statistic.SetRawValue((long)(newValue * statistic.FixedFloatingPointAdjustment));
    }
    /// <summary>
    /// Uses the preferred aggregation type to aggregate samples from a time range.
    /// </summary>
    /// <param name="reader">The reader to use to aggregate the samples.</param>
    /// <param name="samples">An enumeration of samples to aggregate.</param>
    /// <returns>The preferred temporally aggregated sample.</returns>
    public static long? PreferredTemporalAggregation(this IAmbientStatisticReader reader, IEnumerable<long?> samples)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        AggregationTypes types = reader.PreferredTemporalAggregationType;
        if (types == AggregationTypes.None) types = DefaultTemporalAggregation(reader.StatisticType);
        return types.Aggregate(samples);
    }
    /// <summary>
    /// Uses the preferred aggregation type to aggregate samples from different systems.
    /// </summary>
    /// <param name="reader">The reader to use to aggregate the samples.</param>
    /// <param name="samples">An enumeration of samples to aggregate.</param>
    /// <returns>The preferred temporally aggregated sample.</returns>
    public static long? PreferredSpatialAggregation(this IAmbientStatisticReader reader, IEnumerable<long?> samples)
    {
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        AggregationTypes types = reader.PreferredSpatialAggregationType;
        if (types == AggregationTypes.None) types = DefaultSpatialAggregation(reader.StatisticType);
        return types.Aggregate(samples);
    }
    /// <summary>
    /// Uses the specified aggregation type to aggregate samples.
    /// </summary>
    /// <param name="type">The <see cref="AggregationTypes"/> to use to aggregate the samples (only one may be set).</param>
    /// <param name="samples">An enumeration of samples to aggregate.</param>
    /// <returns>The aggregated sample.</returns>
    public static long? Aggregate(this AggregationTypes type, IEnumerable<long?> samples)
    {
        if (samples == null) throw new ArgumentNullException(nameof(samples));
        return type switch
        {
            AggregationTypes.Average => Average(samples),
            AggregationTypes.Min => samples.Min(),
            AggregationTypes.Max => samples.Max(),
            AggregationTypes.MostRecent => samples.LastOrDefault(),
            _ => SumWithCutoff(samples),
        };
    }
    private static long? Average(IEnumerable<long?> samples)
    {
        double? avg = samples.Select(l => (double?)l).Average();
        return (avg == null) ? null : (long?)Math.Round(avg.Value);
    }
    private static long? SumWithCutoff(IEnumerable<long?> samples)
    {
        double? sum = null;
        foreach (long? l in samples)
        {
            if (l != null) sum = (sum ?? 0) + l.Value;
        }
        if (sum > long.MaxValue) return long.MaxValue;
        return (long?)sum;
    }
    /// <summary>
    /// Gets the default temporal (over time) aggregation type for the specified statistic type.
    /// </summary>
    /// <param name="statisicType">The <see cref="AmbientStatisticType"/> for the statistic.</param>
    /// <returns>The default <see cref="AggregationTypes"/> for aggregating samples for specified statistic over time.</returns>
    public static AggregationTypes DefaultTemporalAggregation(this AmbientStatisticType statisicType)
    {
        return statisicType switch
        {
            AmbientStatisticType.Raw => AggregationTypes.Average,
            AmbientStatisticType.Cumulative => AggregationTypes.MostRecent,
            AmbientStatisticType.Min => AggregationTypes.Min,
            AmbientStatisticType.Max => AggregationTypes.Max,
            _ => AggregationTypes.Average,
        };
    }
    /// <summary>
    /// Adds or updates a statistic whose aggregations are those of <paramref name="profile"/> (see <see cref="AggregationProfiles"/>), in place of separate aggregation sets and preferences.
    /// </summary>
    /// <param name="statistics">The <see cref="IAmbientStatistics"/> to add the statistic to.</param>
    /// <param name="type">The <see cref="AmbientStatisticType"/> for the statistic.</param>
    /// <param name="id">A dash-delimited identifier for the statistic.</param>
    /// <param name="name">A name for the statistic, presumably to use as a chart title.</param>
    /// <param name="description">A human-readable description for the statistic.</param>
    /// <param name="profile">The <see cref="AggregationProfile"/> saying how the statistic's values combine over time and across systems.</param>
    /// <param name="replaceIfAlreadyExists">true to use a new statistic even if one already exists, false to return an existing statistic if one already exists.  Default is false.</param>
    /// <param name="initialValue">The initial value for the statistic, if it is created.</param>
    /// <param name="minimumValue">An optional value indicating the minimum possible value, if applicable.</param>
    /// <param name="maximumValue">An optional value indicating the maximum possible value, if applicable.</param>
    /// <param name="units">An optional string describing the units of the statistic (after the decimal point is adjusted by <paramref name="fixedFloatingPointAdjustment"/>).  Lower-cased, not an abbreviation.</param>
    /// <param name="fixedFloatingPointAdjustment">An optional value to divide raw samples by to get the floating-point display value in the units specified by <paramref name="units"/>.  Defaults to 1.0.</param>
    /// <param name="missingSampleHandling">A <see cref="MissingSampleHandling"/> indicating how clients should treat missing samples from this statistic.</param>
    /// <returns>An <see cref="IAmbientStatistic"/> the caller can use to update the statistic samples.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="profile"/> is not one a statistic of <paramref name="type"/> may have (a cumulative statistic may only be a <see cref="AggregationProfile.Count"/>).</exception>
    public static IAmbientStatistic GetOrAddStatistic(this IAmbientStatistics statistics, AmbientStatisticType type, string id, string name, string description, AggregationProfile profile, bool replaceIfAlreadyExists = false, long initialValue = 0, long? minimumValue = null, long? maximumValue = null, string? units = null, double fixedFloatingPointAdjustment = 1.0, MissingSampleHandling missingSampleHandling = MissingSampleHandling.LinearEstimation)
    {
        if (statistics == null) throw new ArgumentNullException(nameof(statistics));
        (AggregationTypes preferredTemporal, AggregationTypes preferredSpatial, AggregationTypes temporal, AggregationTypes spatial) = AggregationProfiles.ReportedFor(type, profile);
        return statistics.GetOrAddStatistic(type, id, name, description, replaceIfAlreadyExists, initialValue, minimumValue, maximumValue, units, fixedFloatingPointAdjustment, temporal, spatial, preferredTemporal, preferredSpatial, missingSampleHandling);
    }
    /// <summary>
    /// Adds or updates a time-based statistic (in seconds) whose aggregations are those of <paramref name="profile"/> (see <see cref="AggregationProfiles"/>).
    /// Raw samples are <see cref="TimeSpan"/> ticks and the adjustment is <see cref="TimeBasedFixedFloatingPointAdjustment"/>, on every platform.
    /// </summary>
    /// <param name="statistics">The <see cref="IAmbientStatistics"/> to add the statistic to.</param>
    /// <param name="type">The <see cref="AmbientStatisticType"/> for the statistic.</param>
    /// <param name="id">A dash-delimited identifier for the statistic.</param>
    /// <param name="name">A name for the statistic, presumably to use as a chart title.</param>
    /// <param name="description">A human-readable description for the statistic.</param>
    /// <param name="profile">The <see cref="AggregationProfile"/> saying how the statistic's values combine over time and across systems.</param>
    /// <param name="replaceIfAlreadyExists">true to use a new statistic even if one already exists, false to return an existing statistic if one already exists.  Default is false.</param>
    /// <param name="initialValue">The initial value for the statistic, in <see cref="TimeSpan"/> ticks, if it is created.</param>
    /// <param name="minimumValue">An optional value indicating the minimum possible value, in <see cref="TimeSpan"/> ticks, if applicable.</param>
    /// <param name="maximumValue">An optional value indicating the maximum possible value, in <see cref="TimeSpan"/> ticks, if applicable.</param>
    /// <param name="missingSampleHandling">A <see cref="MissingSampleHandling"/> indicating how clients should treat missing samples from this statistic.</param>
    /// <returns>An <see cref="IAmbientStatistic"/> the caller can use to update the statistic samples.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="profile"/> is not one a statistic of <paramref name="type"/> may have (a cumulative statistic may only be a <see cref="AggregationProfile.Count"/>).</exception>
    public static IAmbientStatistic GetOrAddTimeBasedStatistic(this IAmbientStatistics statistics, AmbientStatisticType type, string id, string name, string description, AggregationProfile profile, bool replaceIfAlreadyExists = false, long initialValue = 0, long? minimumValue = null, long? maximumValue = null, MissingSampleHandling missingSampleHandling = MissingSampleHandling.LinearEstimation)
    {
        if (statistics == null) throw new ArgumentNullException(nameof(statistics));
        (AggregationTypes preferredTemporal, AggregationTypes preferredSpatial, AggregationTypes temporal, AggregationTypes spatial) = AggregationProfiles.ReportedFor(type, profile);
        return statistics.GetOrAddTimeBasedStatistic(type, id, name, description, replaceIfAlreadyExists, initialValue, minimumValue, maximumValue, temporal, spatial, preferredTemporal, preferredSpatial, missingSampleHandling);
    }
    /// <summary>
    /// Gets the default spatial (cross-system) aggregation type for the specified statistic type.
    /// </summary>
    /// <param name="statisicType">The <see cref="AmbientStatisticType"/> for the statistic.</param>
    /// <returns>The default <see cref="AggregationTypes"/> for aggregating samples for specified statistic across systems.</returns>
    public static AggregationTypes DefaultSpatialAggregation(this AmbientStatisticType statisicType)
    {
        return statisicType switch
        {
            AmbientStatisticType.Raw => AggregationTypes.Average,
            AmbientStatisticType.Cumulative => AggregationTypes.Sum,   // the Count profile: running totals are summed across systems
            AmbientStatisticType.Min => AggregationTypes.Min,
            AmbientStatisticType.Max => AggregationTypes.Max,
            _ => AggregationTypes.Average,
        };
    }
}
