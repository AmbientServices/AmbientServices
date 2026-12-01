using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AmbientServices.Test;

[TestClass]
public class TestStatistics
{
    private static readonly AmbientService<IAmbientStatistics> _AmbientStatistics = Ambient.GetService<IAmbientStatistics>();
    private static readonly IAmbientStatistics AmbientStatistics = _AmbientStatistics.Local;

    [TestMethod]
    public void AmbientPerformanceMetricsBasic()
    {
        Assert.IsNotNull(AmbientStatistics);

        double timeUnitsPerSecond = TimeSpan.TicksPerSecond;    // time statistics are in TimeSpan ticks on every platform
        long startTime = _AmbientStatistics.Global?.ExecutionTime.CurrentRawValue ?? 0;

        IAmbientStatistic counter = AmbientStatistics.GetOrAddStatistic(AmbientStatisticType.Raw, "counter", "counter", "counter test");
        Assert.AreEqual(1, counter.IncrementRaw());
        Assert.AreEqual(3, counter.AddRaw(2));
        Assert.AreEqual(2, counter.DecrementRaw());
        Assert.AreEqual("counter", counter.Id);
        Assert.AreEqual("counter test", counter.Description);
        Assert.AreEqual(5, counter.SetRawMax(5));
        Assert.AreEqual(5, counter.SetRawMax(3));
        Assert.AreEqual(3, counter.SetRawMin(3));
        Assert.AreEqual(3, counter.SetRawMin(5));
        counter.SetValue(10.0f);
        counter.SetValue(10.0);
        counter.SetValue(10L);
        Assert.AreEqual(10, counter.CurrentRawValue);
        Assert.IsNull(counter.ExpectedMinimumRawValue);
        Assert.IsNull(counter.ExpectedMaximumRawValue);
        Assert.AreEqual(1.0, counter.FixedFloatingPointAdjustment);
        IAmbientStatistic sameCounter = AmbientStatistics.GetOrAddStatistic(AmbientStatisticType.Max, "counter", "counter", "counter test");
        Assert.AreEqual(counter, sameCounter);
        IAmbientStatistic replacedCounter = AmbientStatistics.GetOrAddStatistic(AmbientStatisticType.Raw, "counter", "counter", "counter test", true);
        Assert.AreNotEqual(counter, replacedCounter);

        IAmbientStatistic timeBasedCounter = AmbientStatistics.GetOrAddTimeBasedStatistic(AmbientStatisticType.Raw, "time-based", "time-based", "time-based test");
        using ((IDisposable)timeBasedCounter)
        {
            Assert.AreEqual(1, timeBasedCounter.IncrementRaw());
            Assert.AreEqual(3, timeBasedCounter.AddRaw(2));
            Assert.AreEqual(2, timeBasedCounter.DecrementRaw());
            Assert.AreEqual("time-based", timeBasedCounter.Id);
            Assert.AreEqual("time-based test", timeBasedCounter.Description);
            Assert.AreEqual(5, timeBasedCounter.SetRawMax(5));
            Assert.AreEqual(5, timeBasedCounter.SetRawMax(3));
            Assert.AreEqual(3, timeBasedCounter.SetRawMin(3));
            Assert.AreEqual(3, timeBasedCounter.SetRawMin(5));
            Assert.IsNull(counter.ExpectedMinimumRawValue);
            Assert.IsNull(counter.ExpectedMaximumRawValue);
            Assert.AreEqual(1.0, counter.FixedFloatingPointAdjustment);
            timeBasedCounter.SetRawValue(10);
            Assert.AreEqual(10, timeBasedCounter.CurrentRawValue);
            sameCounter = AmbientStatistics.GetOrAddTimeBasedStatistic(AmbientStatisticType.Cumulative, "time-based", "time-based", "time-based test");
            Assert.AreEqual(timeBasedCounter, sameCounter);
            using (replacedCounter = AmbientStatistics.GetOrAddTimeBasedStatistic(AmbientStatisticType.Cumulative, "time-based", "time-based", "time-based test", true))
            {
                Assert.AreNotEqual(timeBasedCounter, replacedCounter);
            }

            using IAmbientStatistic unreplacedCounter = AmbientStatistics.GetOrAddTimeBasedStatistic(AmbientStatisticType.Cumulative, "time-based-2", "time-based-2", "time-based-2 test", false);
            Assert.AreNotEqual(unreplacedCounter, replacedCounter);
        }

        IAmbientStatisticReader executionTime = AmbientStatistics.Statistics["ExecutionTime"];
        long endTime = executionTime.CurrentRawValue;
        replacedCounter.SetRawValue(endTime - startTime);
        Assert.IsGreaterThanOrEqualTo(startTime, endTime);
        Assert.AreEqual(0, executionTime.ExpectedMinimumRawValue);
        Assert.IsNull(executionTime.ExpectedMaximumRawValue);
        Assert.AreEqual(timeUnitsPerSecond, executionTime.FixedFloatingPointAdjustment);

        Assert.IsTrue(AmbientStatistics.RemoveStatistic(counter.Id));
    }
    [TestMethod]
    public void AmbientPerformanceMetricsNotFound()
    {
        IAmbientStatisticReader runTime = AmbientStatistics.ReadStatistic("vchjxoiuhsufihjkvlhjxkhusidohvuicxv");
        Assert.IsNull(runTime);
    }
    [TestMethod]
    public void AmbientPerformanceMetricsRunTime()
    {
        IAmbientStatisticReader runTime = AmbientStatistics.Statistics["ExecutionTime"];
        Assert.Contains(" seconds ", runTime.Description);
        Assert.IsTrue(runTime.AdjustedUnits.Equals("seconds"));

        Assert.AreEqual(runTime, AmbientStatistics.ReadStatistic("ExecutionTime"));

        Assert.IsFalse(AmbientStatistics.RemoveStatistic(runTime.Id));
    }

    [TestMethod]
    public void ProcessExecutionTimeStatistic_Properties()
    {
        BasicAmbientStatistics statisticsSet = new();
        ProcessExecutionTimeStatistic executionTime = new(statisticsSet);
        Assert.AreSame(statisticsSet, executionTime.StatisticsSet);
        Assert.AreEqual(AmbientStatisticType.Cumulative, executionTime.StatisticType);
        Assert.AreEqual("Execution Time", executionTime.Name);
        Assert.AreEqual("ExecutionTime", executionTime.Id);
    }
    [TestMethod]
    public void AmbientPerformanceMetricsProperties()
    {
        IAmbientStatisticReader runTime = AmbientStatistics.Statistics["ExecutionTime"];
        Assert.AreEqual(MissingSampleHandling.LinearEstimation, runTime.MissingSampleHandling);
        Assert.AreEqual(AggregationTypes.Average, runTime.PreferredSpatialAggregationType);
        Assert.AreEqual(AggregationTypes.MostRecent, runTime.PreferredTemporalAggregationType);
        Assert.AreEqual(AggregationTypes.Min | AggregationTypes.Average | AggregationTypes.Max, runTime.SpatialAggregationTypes);
        Assert.AreEqual(AggregationTypes.Min | AggregationTypes.Max | AggregationTypes.MostRecent, runTime.TemporalAggregationTypes);
        IAmbientStatistic counter = AmbientStatistics.GetOrAddStatistic(AmbientStatisticType.Min, nameof(AmbientPerformanceMetricsProperties), nameof(AmbientPerformanceMetricsProperties) + " Test", nameof(AmbientPerformanceMetricsProperties), true
            , 0, null, null, null, 1.0
            , AggregationTypes.Min | AggregationTypes.Average | AggregationTypes.Max
            , AggregationTypes.Min | AggregationTypes.Average | AggregationTypes.Max | AggregationTypes.Sum
            , AggregationTypes.MostRecent, AggregationTypes.MostRecent, MissingSampleHandling.ExponentialEstimation);
        Assert.AreEqual(MissingSampleHandling.ExponentialEstimation, counter.MissingSampleHandling);
        Assert.AreEqual(AggregationTypes.MostRecent, counter.PreferredSpatialAggregationType);
        Assert.AreEqual(AggregationTypes.MostRecent, counter.PreferredTemporalAggregationType);
        Assert.AreEqual(AggregationTypes.Min | AggregationTypes.Average | AggregationTypes.Max | AggregationTypes.Sum, counter.SpatialAggregationTypes);
        Assert.AreEqual(AggregationTypes.Min | AggregationTypes.Average | AggregationTypes.Max, counter.TemporalAggregationTypes);
    }
    [TestMethod]
    public void AmbientPerformanceMetricsException()
    {
        using IAmbientStatistic stat = AmbientStatistics.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(AmbientPerformanceMetricsException), "exception", "exception test");
        foreach (KeyValuePair<string, IAmbientStatisticReader> kvp in AmbientStatistics.Statistics)
        {
            // is this one readonly?
            if (kvp.Value is not IAmbientStatistic)
            {
                Assert.Throws<InvalidOperationException>(() => AmbientStatistics.GetOrAddTimeBasedStatistic(AmbientStatisticType.Raw, kvp.Key, kvp.Key, "", false));
                break;
            }
        }
    }
    [TestMethod]
    public void PreferredSpatialAggregation()
    {
        IAmbientStatistics stats = new BasicAmbientStatistics();
        using IAmbientStatistic statAverage = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statAverage), nameof(statAverage), $"test {nameof(statAverage)}", preferredSpatialAggregationType: AggregationTypes.Average, preferredTemporalAggregationType: AggregationTypes.Average);
        using IAmbientStatistic statMin = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statMin), nameof(statMin), $"test {nameof(statMin)}", preferredSpatialAggregationType: AggregationTypes.Min, preferredTemporalAggregationType: AggregationTypes.Min);
        using IAmbientStatistic statMax = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statMax), nameof(statMax), $"test {nameof(statMax)}", preferredSpatialAggregationType: AggregationTypes.Max, preferredTemporalAggregationType: AggregationTypes.Max);
        using IAmbientStatistic statMostRecent = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statMostRecent), nameof(statMostRecent), $"test {nameof(statMostRecent)}", preferredSpatialAggregationType: AggregationTypes.MostRecent, preferredTemporalAggregationType: AggregationTypes.MostRecent);
        using IAmbientStatistic statOther = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statOther), nameof(statOther), $"test {nameof(statOther)}", preferredSpatialAggregationType: AggregationTypes.Sum, preferredTemporalAggregationType: AggregationTypes.Sum);
        long?[] samples1 = new long?[] { 10, null, 11, 12, 15, 14, 13 };

        Assert.AreEqual(12, statAverage.PreferredSpatialAggregation(samples1));
        Assert.AreEqual(10, statMin.PreferredSpatialAggregation(samples1));
        Assert.AreEqual(15, statMax.PreferredSpatialAggregation(samples1));
        Assert.AreEqual(13, statMostRecent.PreferredSpatialAggregation(samples1));
        Assert.AreEqual(75, statOther.PreferredSpatialAggregation(samples1));

        long?[] samples2 = new long?[] { null };
        Assert.IsNull(statAverage.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statMin.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statMax.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statMostRecent.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statOther.PreferredSpatialAggregationType.Aggregate(samples2));
    }
    [TestMethod]
    public void PreferredTemporalAggregation()
    {
        IAmbientStatistics stats = new BasicAmbientStatistics();
        using IAmbientStatistic statAverage = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statAverage), nameof(statAverage), $"test {nameof(statAverage)}", preferredSpatialAggregationType: AggregationTypes.Average, preferredTemporalAggregationType: AggregationTypes.Average);
        using IAmbientStatistic statMin = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statMin), nameof(statMin), $"test {nameof(statMin)}", preferredSpatialAggregationType: AggregationTypes.Min, preferredTemporalAggregationType: AggregationTypes.Min);
        using IAmbientStatistic statMax = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statMax), nameof(statMax), $"test {nameof(statMax)}", preferredSpatialAggregationType: AggregationTypes.Max, preferredTemporalAggregationType: AggregationTypes.Max);
        using IAmbientStatistic statMostRecent = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statMostRecent), nameof(statMostRecent), $"test {nameof(statMostRecent)}", preferredSpatialAggregationType: AggregationTypes.MostRecent, preferredTemporalAggregationType: AggregationTypes.MostRecent);
        using IAmbientStatistic statOther = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(statOther), nameof(statOther), $"test {nameof(statOther)}", preferredSpatialAggregationType: AggregationTypes.Sum, preferredTemporalAggregationType: AggregationTypes.Sum);
        long?[] samples1 = new long?[] { 10, null, 11, 12, 15, 14, 13 };

        Assert.AreEqual(12, statAverage.PreferredTemporalAggregation(samples1));
        Assert.AreEqual(10, statMin.PreferredTemporalAggregation(samples1));
        Assert.AreEqual(15, statMax.PreferredTemporalAggregation(samples1));
        Assert.AreEqual(13, statMostRecent.PreferredTemporalAggregation(samples1));
        Assert.AreEqual(75, statOther.PreferredTemporalAggregation(samples1));

        long?[] samples2 = new long?[] { null };
        Assert.IsNull(statAverage.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statMin.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statMax.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statMostRecent.PreferredSpatialAggregationType.Aggregate(samples2));
        Assert.IsNull(statOther.PreferredSpatialAggregationType.Aggregate(samples2));
    }
    [TestMethod]
    public void NullReferenceExceptions()
    {
        IAmbientStatistic nullStat = null!;
        Assert.Throws<ArgumentNullException>(() => nullStat.SetValue(0L));
        Assert.Throws<ArgumentNullException>(() => nullStat.SetValue(0f));
        Assert.Throws<ArgumentNullException>(() => nullStat.SetValue(0.0));
    }
    [TestMethod]
    public void DefaultAggregations()
    {
        Assert.AreEqual(AggregationTypes.Average, AmbientStatisticType.Raw.DefaultTemporalAggregation());
        Assert.AreEqual(AggregationTypes.MostRecent, AmbientStatisticType.Cumulative.DefaultTemporalAggregation());
        Assert.AreEqual(AggregationTypes.Min, AmbientStatisticType.Min.DefaultTemporalAggregation());
        Assert.AreEqual(AggregationTypes.Max, AmbientStatisticType.Max.DefaultTemporalAggregation());
        Assert.AreEqual(AggregationTypes.Average, ((AmbientStatisticType)(-1)).DefaultTemporalAggregation());

        Assert.AreEqual(AggregationTypes.Average, AmbientStatisticType.Raw.DefaultSpatialAggregation());
        Assert.AreEqual(AggregationTypes.Sum, AmbientStatisticType.Cumulative.DefaultSpatialAggregation());
        Assert.AreEqual(AggregationTypes.Min, AmbientStatisticType.Min.DefaultSpatialAggregation());
        Assert.AreEqual(AggregationTypes.Max, AmbientStatisticType.Max.DefaultSpatialAggregation());
        Assert.AreEqual(AggregationTypes.Average, ((AmbientStatisticType)(-1)).DefaultSpatialAggregation());
    }
    [TestMethod]
    public void EachProfile_ReportsOnePairForEachTypeItAllows_AndThePairNamesItBack()
    {
        foreach (AmbientStatisticType type in new[] { AmbientStatisticType.Raw, AmbientStatisticType.Cumulative, AmbientStatisticType.Min, AmbientStatisticType.Max })
        {
            HashSet<(AggregationTypes, AggregationTypes)> pairs = [];
            foreach (AggregationProfile profile in AggregationProfiles.All)
            {
                if (!AggregationProfiles.Allows(type, profile))
                {
                    Assert.Throws<ArgumentOutOfRangeException>(() => AggregationProfiles.ReportedFor(type, profile));
                    continue;
                }
                (AggregationTypes preferredTemporal, AggregationTypes preferredSpatial, AggregationTypes temporal, AggregationTypes spatial) = AggregationProfiles.ReportedFor(type, profile);
                Assert.IsTrue(pairs.Add((preferredTemporal, preferredSpatial)), $"{type} {profile} reports a pair another profile reports");
                Assert.AreEqual(profile, AggregationProfiles.Of(type, preferredTemporal, preferredSpatial));
                Assert.AreEqual(preferredTemporal, temporal & preferredTemporal, "the preferred aggregation over time is allowed");
                Assert.AreEqual(preferredSpatial, spatial & preferredSpatial, "the preferred aggregation across systems is allowed");
            }
            Assert.AreEqual(AggregationProfiles.DefaultFor(type), AggregationProfiles.Of(type, type.DefaultTemporalAggregation(), type.DefaultSpatialAggregation()), "the type's default aggregations are its default profile");
        }
        Assert.AreEqual(AggregationProfile.None, AggregationProfiles.Of(AmbientStatisticType.Cumulative, AggregationTypes.Average, AggregationTypes.Sum), "a counter declared with a level's aggregations has no profile");
        Assert.Throws<ArgumentOutOfRangeException>(() => AggregationProfiles.Describe(AggregationProfile.None));
    }
    [TestMethod]
    public void EveryView_IsEitherOrderOnlyWhenBothAggregationsAreTheSameCombinableOne()
    {
        foreach (AggregationProfile profile in AggregationProfiles.All)
        {
            AggregationProfileDescription description = AggregationProfiles.Describe(profile);
            Assert.AreEqual(profile, description.Profile);
            Assert.AreEqual(description.Views.Count(), description.Views.Select(view => view.Name).Distinct(StringComparer.Ordinal).Count(), $"{profile}'s view names are unique");
            foreach (AggregationView view in description.Views)
            {
                bool same = view.Temporal == view.Spatial && view.Temporal != AggregationTypes.Average;
                Assert.AreEqual(same, view.Order == AggregationOrder.Either, $"{profile} {view.Name}");
            }
        }
        Assert.AreEqual(AggregationOrder.OverTimeFirst, AggregationProfiles.Describe(AggregationProfile.Total).Preferred.Order, "a latest reading is each system's own");
        Assert.AreEqual(AggregationOrder.AcrossSystemsFirst, AggregationProfiles.Describe(AggregationProfile.Level).Preferred.Order, "a total at a moment combines simultaneous values");
    }
    [TestMethod]
    public void AStatisticAddedWithAProfile_ReportsIt()
    {
        IAmbientStatistics stats = new BasicAmbientStatistics();
        using IAmbientStatistic pending = stats.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(pending), nameof(pending), "pending requests", AggregationProfile.Level);
        Assert.AreEqual(AggregationTypes.Average, pending.PreferredTemporalAggregationType);
        Assert.AreEqual(AggregationTypes.Sum, pending.PreferredSpatialAggregationType);
        Assert.AreEqual(AggregationProfile.Level, AggregationProfiles.Of(pending));
#if !NETSTANDARD2_0
        Assert.AreEqual(AggregationProfile.Level, ((IAmbientStatisticReader)pending).AggregationProfile);
#endif
        using IAmbientStatistic requests = stats.GetOrAddStatistic(AmbientStatisticType.Cumulative, nameof(requests), nameof(requests), "requests");
        Assert.AreEqual(AggregationProfile.Count, AggregationProfiles.Of(requests), "a cumulative statistic declared the older way, with no aggregations, is a count");
        using IAmbientStatistic seconds = stats.GetOrAddTimeBasedStatistic(AmbientStatisticType.Max, nameof(seconds), nameof(seconds), "slowest", AggregationProfile.Peak);
        Assert.AreEqual(AggregationProfile.Peak, AggregationProfiles.Of(seconds));
        Assert.Throws<ArgumentOutOfRangeException>(() => stats.GetOrAddStatistic(AmbientStatisticType.Cumulative, "refused", "refused", "refused", AggregationProfile.Level));
        Assert.AreEqual(AggregationProfile.None, AggregationProfiles.Of(stats.ExecutionTime), "the rate denominator is averaged across systems, which no profile does to a running total");
    }
    [TestMethod]
    public void StatisticsMissingSamples()
    {
        long?[] samples;

        samples = MissingSampleHandling.Skip.HandleMissingSamples(new long?[] { null, null, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, Array.Empty<long?>());
        samples = MissingSampleHandling.Skip.HandleMissingSamples(new long?[] { null, 10, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10 });
        samples = MissingSampleHandling.Skip.HandleMissingSamples(new long?[] { null, 10, null, 20, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 20 });
        samples = MissingSampleHandling.Skip.HandleMissingSamples(new long?[] { 10, null, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 20, 30, 40 });
        samples = MissingSampleHandling.Skip.HandleMissingSamples(new long?[] { 10, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 20, 30, 40 });

        samples = MissingSampleHandling.Zero.HandleMissingSamples(new long?[] { null, null, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 0, 0, 0, 0, 0 });
        samples = MissingSampleHandling.Zero.HandleMissingSamples(new long?[] { null, 10, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 0, 10, 0, 0, 0 });
        samples = MissingSampleHandling.Zero.HandleMissingSamples(new long?[] { null, 10, null, 20, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 0, 10, 0, 20, 0 });
        samples = MissingSampleHandling.Zero.HandleMissingSamples(new long?[] { 10, null, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 0, 20, 30, 40 });
        samples = MissingSampleHandling.Zero.HandleMissingSamples(new long?[] { 10, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 20, 30, 40 });

        samples = MissingSampleHandling.LinearEstimation.HandleMissingSamples(new long?[] { null, null, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { null, null, null, null, null });
        samples = MissingSampleHandling.LinearEstimation.HandleMissingSamples(new long?[] { null, 10, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 10, 10, 10, 10 });
        samples = MissingSampleHandling.LinearEstimation.HandleMissingSamples(new long?[] { null, 10, null, 20, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 5, 10, 15, 20, 25 });
        samples = MissingSampleHandling.LinearEstimation.HandleMissingSamples(new long?[] { null, 10, null, null, 20, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 7, 10, 13, 17, 20, 23 });
        samples = MissingSampleHandling.LinearEstimation.HandleMissingSamples(new long?[] { 10, null, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 15, 20, 30, 40 });
        samples = MissingSampleHandling.LinearEstimation.HandleMissingSamples(new long?[] { 10, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 20, 30, 40 });
        // ONE SAMPLE FIRST, then only missing ones: nothing to extrapolate from, so it is repeated (this threw before)
        foreach (MissingSampleHandling estimation in new[] { MissingSampleHandling.LinearEstimation, MissingSampleHandling.ExponentialEstimation, MissingSampleHandling.LogarithmicEstimation })
        {
            AssertArraysEqualByValue(estimation.HandleMissingSamples(new long?[] { 5, null }).ToArray(), new long?[] { 5, 5 });
            AssertArraysEqualByValue(estimation.HandleMissingSamples(new long?[] { 5, null, null }).ToArray(), new long?[] { 5, 5, 5 });
        }

        samples = MissingSampleHandling.ExponentialEstimation.HandleMissingSamples(new long?[] { null, null, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { null, null, null, null, null });
        samples = MissingSampleHandling.ExponentialEstimation.HandleMissingSamples(new long?[] { null, 10, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 10, 10, 10, 10 });
        samples = MissingSampleHandling.ExponentialEstimation.HandleMissingSamples(new long?[] { null, 10, null, 20, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 7, 10, 14, 20, 28 });
        samples = MissingSampleHandling.ExponentialEstimation.HandleMissingSamples(new long?[] { null, 10, null, null, 20, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 8, 10, 13, 16, 20, 25 });
        samples = MissingSampleHandling.ExponentialEstimation.HandleMissingSamples(new long?[] { 10, null, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 14, 20, 30, 40 });
        samples = MissingSampleHandling.ExponentialEstimation.HandleMissingSamples(new long?[] { 10, 20, 30, 40 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 20, 30, 40 });

        samples = MissingSampleHandling.LogarithmicEstimation.HandleMissingSamples(new long?[] { null, null, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { null, null, null, null, null });
        samples = MissingSampleHandling.LogarithmicEstimation.HandleMissingSamples(new long?[] { null, 10, null, null, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 10, 10, 10, 10 });
        samples = MissingSampleHandling.LogarithmicEstimation.HandleMissingSamples(new long?[] { null, 10, null, 11, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 8, 10, 11, 11, 11 });
        samples = MissingSampleHandling.LogarithmicEstimation.HandleMissingSamples(new long?[] { null, 10, null, null, 11, null }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 9, 10, 10, 11, 11, 11 });
        samples = MissingSampleHandling.LogarithmicEstimation.HandleMissingSamples(new long?[] { 10, null, 11, 13, 14 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 11, 11, 13, 14 });
        samples = MissingSampleHandling.LogarithmicEstimation.HandleMissingSamples(new long?[] { 10, 11, 13, 14 }).ToArray();
        AssertArraysEqualByValue(samples, new long?[] { 10, 11, 13, 14 });
    }
    private static void AssertArraysEqualByValue(long?[] a, long?[] b)
    {
        Assert.IsTrue(a.SequenceEqual(b));
    }
    [TestMethod]
    public void AmbientRatioStatistics()
    {
        using IAmbientStatistic requests = AmbientStatistics.GetOrAddStatistic(AmbientStatisticType.Raw, "total_requests", "Total Requests", "The total number of requests");
        IAmbientStatisticReader executionTime = AmbientStatistics.Statistics["ExecutionTime"];
        using IAmbientRatioStatistic requestsPerSecond1 = AmbientStatistics.GetOrAddRatioStatistic("requestsPerSecond1", "requestsPerSecond", "requests per second", false, "r/s", requests.Id, true, executionTime.Id, true);
        using IAmbientRatioStatistic requestsPerSecond2 = AmbientStatistics.GetOrAddRatioStatistic("requestsPerSecond2", "requestsPerSecond", "requests per second", false, null, requests.Id, true, executionTime.Id, true);
        {
            using IAmbientRatioStatistic requestsPerSecond3 = AmbientStatistics.GetOrAddRatioStatistic("requests", "requests", "requests", true, null, requests.Id, true, null, true);
        }
        IAmbientRatioStatistic stat = AmbientStatistics.RatioStatistics["requestsPerSecond1"];
        Assert.AreEqual(_AmbientStatistics.Local, stat.StatisticsSet);
        Assert.AreEqual(requestsPerSecond1, stat);
        Assert.AreEqual(requests.Id, stat.NumeratorStatisticId);
        Assert.IsTrue(stat.NumeratorDelta);
        Assert.AreEqual(executionTime.Id, stat.DenominatorStatisticId);
        Assert.IsTrue(stat.DenominatorDelta);
        Assert.AreEqual("r/s", stat.AdjustedUnits);
        Assert.AreEqual("requestsPerSecond1", stat.Id);
        Assert.AreEqual("requestsPerSecond", stat.Name);
        Assert.AreEqual("requests per second", stat.Description);
    }
    [TestMethod]
    public void AmbientRatioStatisticReplaceAndRemove()
    {
        using IAmbientStatistic requests = AmbientStatistics.GetOrAddStatistic(AmbientStatisticType.Raw, nameof(AmbientRatioStatisticReplaceAndRemove) + "-requests", "requests", "requests");
        string ratioId = nameof(AmbientRatioStatisticReplaceAndRemove) + "-ratio";
        IAmbientRatioStatistic first = AmbientStatistics.GetOrAddRatioStatistic(ratioId, "ratio", "ratio", false, "r/s", requests.Id, true, null, true);
        // replaceIfAlreadyExists: true replaces the existing entry with a new instance
        IAmbientRatioStatistic replacement = AmbientStatistics.GetOrAddRatioStatistic(ratioId, "ratio", "ratio-replaced", true, "r/s", requests.Id, true, null, true);
        Assert.AreNotSame(first, replacement);
        Assert.AreSame(replacement, AmbientStatistics.RatioStatistics[ratioId]);
        // remove the ratio statistic explicitly
        Assert.IsTrue(AmbientStatistics.RemoveRatioStatistic(ratioId));
        Assert.IsFalse(AmbientStatistics.RatioStatistics.ContainsKey(ratioId));
        // removing again returns false because it is already gone
        Assert.IsFalse(AmbientStatistics.RemoveRatioStatistic(ratioId));
    }
    [TestMethod]
    public void TimeStatisticsUseTimeSpanTicksOnEveryPlatform()
    {
        // the unit is fixed by contract, not by the platform's Stopwatch.Frequency (10^7 on Windows, 10^9 on Linux and macOS)
        IAmbientStatistics stats = new BasicAmbientStatistics();
        Assert.AreEqual(10_000_000.0, stats.ExecutionTime.FixedFloatingPointAdjustment);
        Assert.AreEqual(IAmbientStatisticsExtensions.TimeBasedFixedFloatingPointAdjustment, stats.ExecutionTime.FixedFloatingPointAdjustment);
        Assert.AreEqual("seconds", stats.ExecutionTime.AdjustedUnits);
        using IAmbientStatistic timeBased = stats.GetOrAddTimeBasedStatistic(AmbientStatisticType.Cumulative, nameof(TimeStatisticsUseTimeSpanTicksOnEveryPlatform), "time", "time");
        Assert.AreEqual(10_000_000.0, timeBased.FixedFloatingPointAdjustment);
        Assert.AreEqual("seconds", timeBased.AdjustedUnits);
        using IAmbientStatistic profiled = stats.GetOrAddTimeBasedStatistic(AmbientStatisticType.Max, nameof(TimeStatisticsUseTimeSpanTicksOnEveryPlatform) + "-Peak", "peak", "peak", AggregationProfile.Peak);
        Assert.AreEqual(10_000_000.0, profiled.FixedFloatingPointAdjustment);
        Assert.AreEqual("seconds", profiled.AdjustedUnits);
        timeBased.AddRaw(TimeSpan.FromMilliseconds(1500).Ticks);
        Assert.AreEqual(1.5, timeBased.CurrentRawValue / timeBased.FixedFloatingPointAdjustment);
        timeBased.SetValue(2.25);
        Assert.AreEqual(22_500_000, timeBased.CurrentRawValue);
    }
    [TestMethod]
    public void ExecutionTimeCountsTimeSpanTicks()
    {
        using (AmbientClock.Pause())
        {
            ProcessExecutionTimeStatistic executionTime = new(new BasicAmbientStatistics());
            Assert.AreEqual(0, executionTime.CurrentRawValue);
            AmbientClock.SkipAhead(TimeSpan.FromSeconds(3));
            Assert.AreEqual(30_000_000, executionTime.CurrentRawValue, "three seconds is 3 * 10^7 raw on every platform");
            Assert.AreEqual(3.0, executionTime.CurrentRawValue / executionTime.FixedFloatingPointAdjustment);
            AmbientClock.SkipAhead(TimeSpan.FromMilliseconds(250));
            Assert.AreEqual(32_500_000, executionTime.CurrentRawValue);
        }
    }
}
