using AmbientServices.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AmbientServices.Test;

[TestClass]
public class TestPseudorandom
{
    // a uniform stream's AverageFrequencyDecreaseFactor has a standard deviation of about 24 over 65,536 buckets and 68 over 32,768 (measured over 1,000 seeds), so these bounds are about six of those
    private const double UniformFactorBound64K = 150;
    private const double UniformFactorBound32K = 400;

    [TestMethod]
    public void PseudorandomMultithreadedDistributionUInt32()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        int count = 655360;
        Parallel.For(0, count,
            i =>
            {
                ++distribution[Pseudorandom.Next.NextUInt32 >> 16];
            }
        );
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation);

        double df = AverageFrequencyDecreaseFactor(distribution);
        Assert.IsLessThan(1000, df, df.ToString());
    }
    [TestMethod]
    public void PseudorandomSerialDistributionUInt32()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = Pseudorandom.Next;
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextUInt32 >> 16];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation);

        Assert.IsLessThan(UniformFactorBound64K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());

        distribution = new int[ushort.MaxValue + 1];
        rand = Pseudorandom.Next;
        count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[(int)(rand.NextUInt32 & 0xffff)];
        }
        // compute the standard deviation
        standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation);

        Assert.IsLessThan(UniformFactorBound64K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());
    }
    [TestMethod]
    public void PseudorandomSerialDistributionInt32()
    {
        int[] distribution = new int[short.MaxValue + 1];
        Pseudorandom rand = Pseudorandom.Next;
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextInt32 >> 16];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation, standardDeviation.ToString());

        Assert.IsLessThan(UniformFactorBound32K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());

        distribution = new int[ushort.MaxValue + 1];
        rand = Pseudorandom.Next;
        count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextInt32 & 0xffff];
        }
        // compute the standard deviation
        standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation, standardDeviation.ToString());

        Assert.IsLessThan(UniformFactorBound64K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());
    }
    [TestMethod]
    public void PseudorandomMultithreadedDistributionUInt64()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        int count = 655360;
        Parallel.For(0, count,
            i =>
            {
                ++distribution[(int)(Pseudorandom.Next.NextUInt64 >> 48)];
            }
        );
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation, standardDeviation.ToString());

        Assert.IsLessThan(200, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());
    }
    [TestMethod]
    public void PseudorandomSerialDistributionUInt64()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = Pseudorandom.Next;
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[(int)(rand.NextUInt64 >> 48)];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation, standardDeviation.ToString());

        Assert.IsLessThan(UniformFactorBound64K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());

        distribution = new int[ushort.MaxValue + 1];
        rand = Pseudorandom.Next;
        count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[(int)(rand.NextUInt64 & 0xffff)];
        }
        // compute the standard deviation
        standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation, standardDeviation.ToString());

        Assert.IsLessThan(UniformFactorBound64K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());
    }
    [TestMethod]
    public void PseudorandomSerialDistributionInt64()
    {
        int[] distribution = new int[short.MaxValue + 1];
        Pseudorandom rand = Pseudorandom.Next;
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[(int)(rand.NextInt64 >> 48)];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation, standardDeviation.ToString());

        Assert.IsLessThan(UniformFactorBound32K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());

        distribution = new int[ushort.MaxValue + 1];
        rand = Pseudorandom.Next;
        count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[(int)(rand.NextUInt64 & 0xffff)];
        }
        // compute the standard deviation
        standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsLessThan(25.0, standardDeviation, standardDeviation.ToString());

        Assert.IsLessThan(UniformFactorBound64K, AverageFrequencyDecreaseFactor(distribution), AverageFrequencyDecreaseFactor(distribution).ToString());
    }

    private static double StandardDeviation(IEnumerable<int> values, int count, double mean)
    {
        return Math.Sqrt(values.Select(x => (x - mean) * (x - mean)).Sum() / count);
    }
    private static double AverageFrequencyDecreaseFactor(IReadOnlyList<int> values, int chunkSize = 64)
    {
        int[] summedCounts = new int[values.Count / chunkSize];
        for (int loop = 0; loop < summedCounts.Length; ++loop)
        {
            for (int c = 0; c < chunkSize && loop * chunkSize + c < values.Count; ++c)
            {
                summedCounts[loop] += values[loop * chunkSize + c];
            }
        }
        double squareDiffTotal = 0.0;
        for (int loop = 0; loop < summedCounts.Length - 1; ++loop)
        {
            double squareDiff = 1.0 * (summedCounts[loop] - summedCounts[loop + 1]) * 1.0 * (summedCounts[loop] - summedCounts[loop + 1]);
            if (summedCounts[loop] < summedCounts[loop + 1]) squareDiff = -squareDiff;
            squareDiffTotal += squareDiff;
        }
        return squareDiffTotal / (1 + summedCounts.Length);
    }

    [TestMethod]
    public void PseudorandomSerialUsuallySmallDistributionUInt32()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = new(4387617);
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextUInt32UsuallySmall >> 16];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsGreaterThan(200.0, standardDeviation);

        Assert.IsGreaterThan(1000, AverageFrequencyDecreaseFactor(distribution));
    }

    [TestMethod]
    public void PseudorandomSerialUsuallySmallDistributionUInt64()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = new(4387617);
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextUInt64UsuallySmall >> 48];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsGreaterThan(200.0, standardDeviation);

        Assert.IsGreaterThan(1000, AverageFrequencyDecreaseFactor(distribution));
    }

    [TestMethod]
    public void PseudorandomSerialUsuallySmallDistributionInt32Default()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = new(4387617);
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextInt32UsuallySmall >> 16];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsGreaterThan(5.0, standardDeviation);

        Assert.IsGreaterThan(1000, AverageFrequencyDecreaseFactor(distribution));
    }

    [TestMethod]
    public void PseudorandomSerialUsuallySmallDistributionInt32Ranged()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = new(4387617);
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextInt32UsuallySmall >> 16];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsGreaterThan(200.0, standardDeviation);

        Assert.IsGreaterThan(1000, AverageFrequencyDecreaseFactor(distribution));
    }

    [TestMethod]
    public void PseudorandomSerialUsuallySmallDistributionInt64Default()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = new(4387617);
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextInt64UsuallySmall >> 48];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsGreaterThan(5.0, standardDeviation);

        Assert.IsGreaterThan(1000, AverageFrequencyDecreaseFactor(distribution));
    }

    [TestMethod]
    public void PseudorandomSerialUsuallySmallDistributionInt64Ranged()
    {
        int[] distribution = new int[ushort.MaxValue + 1];
        Pseudorandom rand = new(4387617);
        int count = 655360;
        for (int loop = 0; loop < count; ++loop)
        {
            ++distribution[rand.NextInt64UsuallySmall >> 48];
        }
        // compute the standard deviation
        double standardDeviation = StandardDeviation(distribution, distribution.Length, (double)count / distribution.Length);
        Assert.IsGreaterThan(200.0, standardDeviation);

        Assert.IsGreaterThan(1000, AverageFrequencyDecreaseFactor(distribution));
    }

    [TestMethod]
    public void PseudorandomSplitMix64ReferenceValues()
    {
        // the published SplitMix64 outputs for these seeds, so the stream matches every other SplitMix64 implementation
        Pseudorandom rand = new(1234567L);
        Assert.AreEqual(6457827717110365317UL, rand.NextUInt64);
        Assert.AreEqual(3203168211198807973UL, rand.NextUInt64);
        Assert.AreEqual(9817491932198370423UL, rand.NextUInt64);
        rand = new Pseudorandom(0L);
        Assert.AreEqual(0xE220A8397B1DCDAFUL, rand.NextUInt64);
        Assert.AreEqual(0x6E789E6AA1B965F4UL, rand.NextUInt64);
        // 32-bit values are the high half of one 64-bit draw
        rand = new Pseudorandom(0L);
        Assert.AreEqual(0xE220A839U, rand.NextUInt32);
    }
    [TestMethod]
    public void PseudorandomRareEventsSpreadUnderPowerOfTwoRange()
    {
        // a 1% event, from a range that is a power of two, should never go 2,000 draws without happening (a uniform stream does so about once in 500 million windows)
        const ulong Range = 1UL << 53;
        const ulong Threshold = Range / 100;
        const int Draws = 1_000_000;
        Pseudorandom rand = new(20261111L);
        int events = 0;
        int sinceLast = 0;
        int longestGap = 0;
        for (int draw = 0; draw < Draws; ++draw)
        {
            if (rand.NextUInt64Ranged(0, Range) < Threshold)
            {
                ++events;
                sinceLast = 0;
            }
            else if (++sinceLast > longestGap) longestGap = sinceLast;
        }
        Assert.IsLessThan(2_000, longestGap, $"longest gap {longestGap}, events {events}");
        Assert.IsGreaterThan(Draws / 100 * 95 / 100, events, $"events {events}");
        Assert.IsLessThan(Draws / 100 * 105 / 100, events, $"events {events}");
    }
    [TestMethod]
    public void PseudorandomRanged()
    {
        Pseudorandom rand = new(4387617);
        Assert.Throws<ArgumentException>(() => rand.NextInt32Ranged(10, 9));
        Assert.Throws<ArgumentException>(() => rand.NextInt32SignedRanged(0, -100));
        Assert.Throws<ArgumentException>(() => rand.NextUInt32Ranged(10, 9));
        Assert.Throws<ArgumentException>(() => rand.NextInt64Ranged(10, 9));
        Assert.Throws<ArgumentException>(() => rand.NextInt64SignedRanged(0, -100));
        Assert.Throws<ArgumentException>(() => rand.NextUInt64Ranged(10, 9));
        Assert.AreEqual(9, rand.NextInt32Ranged(9, 9));
        Assert.AreEqual(-1, rand.NextInt32SignedRanged(-1, -1));
        Assert.AreEqual(9U, rand.NextUInt32Ranged(9, 9));
        Assert.AreEqual(9L, rand.NextInt64Ranged(9, 9));
        Assert.AreEqual(-1L, rand.NextInt64SignedRanged(-1, -1));
        Assert.AreEqual(9UL, rand.NextUInt64Ranged(9, 9));
    }
    [TestMethod]
    public void PseudorandomSigned()
    {
        int loops = 10000;
        double regularAbsSum;
        double regularSum;
        double smallAbsSum;
        double smallSum;
        int smallNegatives;
        Pseudorandom rand;

        regularAbsSum = 0;
        regularSum = 0;
        smallAbsSum = 0;
        smallSum = 0;
        smallNegatives = 0;
        rand = new Pseudorandom(4387617);
        for (int loop = 0; loop < loops; ++loop)
        {
            int normal = rand.NextInt32Signed;
            regularAbsSum += Math.Abs(normal);
            regularSum += normal;
            int small = rand.NextInt32SignedUsuallySmall;
            smallAbsSum += Math.Abs(small);
            smallSum += small;
            if (small < 0) ++smallNegatives;
        }
        // bounds are about six standard deviations of each measure over 1,000 seeds
        Assert.IsGreaterThan(int.MaxValue / 4, regularAbsSum / loops);
        Assert.IsLessThan(.03, Math.Abs(regularSum) / loops / int.MaxValue);
        Assert.IsLessThan(.06, Math.Abs(regularSum / regularAbsSum));
        Assert.IsLessThan(.1, Math.Abs(smallAbsSum / regularAbsSum));
        Assert.IsGreaterThan(int.MaxValue / 2_000, smallAbsSum / loops);
        Assert.IsLessThan(int.MaxValue / 500, Math.Abs(smallSum) / loops);
        Assert.IsLessThan(.4, Math.Abs(smallSum / smallAbsSum));
        Assert.IsGreaterThan(.47, smallNegatives / (double)loops);
        Assert.IsLessThan(.53, smallNegatives / (double)loops);

        regularAbsSum = 0;
        regularSum = 0;
        smallAbsSum = 0;
        smallSum = 0;
        smallNegatives = 0;
        rand = new Pseudorandom(4387617);
        for (int loop = 0; loop < loops; ++loop)
        {
            long normal = rand.NextInt64Signed;
            regularAbsSum += Math.Abs(normal);
            regularSum += normal;
            long small = rand.NextInt64SignedUsuallySmall;
            smallAbsSum += Math.Abs(small);
            smallSum += small;
            if (small < 0) ++smallNegatives;
        }
        Assert.IsGreaterThan(long.MaxValue / 4, regularAbsSum / loops);
        Assert.IsLessThan(.03, Math.Abs(regularSum) / loops / long.MaxValue);
        Assert.IsLessThan(.06, Math.Abs(regularSum / regularAbsSum));
        Assert.IsLessThan(.1, Math.Abs(smallAbsSum / regularAbsSum));
        Assert.IsGreaterThan(long.MaxValue / 5_000_000, smallAbsSum / loops);
        // the 64-bit usually-small values are heavy-tailed enough that one value can dominate their sum, so their balance is checked by sign instead
        Assert.IsGreaterThan(.47, smallNegatives / (double)loops);
        Assert.IsLessThan(.53, smallNegatives / (double)loops);
    }

    enum NormalEnum
    {
        Value1,
        Value2,
    }
    [Flags]
    enum FlagsEnum
    {
        None = 0,
        Bit1 = 1,
        Bit2 = 2,
        Bit3 = 4,
        Bit4 = 8,
        Bit5 = 16,
        Bit6 = 32,
        Bit7 = 64,
        Bit8 = 128,
    }

    [TestMethod]
    public void PseudorandomDataGenerator()
    {
        for (int seed = 0; seed < 4000; seed += 37)
        {
            int multiplier = Pseudorandom.Next.NextSignMultiplier;
        }
        Int32 i32 = Pseudorandom.Next.NextInt32Signed;
        Int64 i64 = Pseudorandom.Next.NextInt64Signed;
        UInt32 ui32 = Pseudorandom.Next.NextUInt32;
        UInt64 ui64 = Pseudorandom.Next.NextUInt64;
        Decimal d = Pseudorandom.Next.NextDecimal;
        i32 = Pseudorandom.Next.NextInt32Ranged(0, 78902);
        i32 = Pseudorandom.Next.NextInt32Ranged(-92, 78902);
        i32 = Pseudorandom.Next.NextInt32Ranged(1, 78902);
        i32 = Pseudorandom.Next.NextInt32Ranged(-92, 78902);
        i32 = Pseudorandom.Next.NextInt32SignedRanged(0, 78902);
        i32 = Pseudorandom.Next.NextInt32SignedRanged(-92, 78902);
        i32 = Pseudorandom.Next.NextInt32SignedRanged(1, 78902);
        i32 = Pseudorandom.Next.NextInt32SignedRanged(-92, 78902);
        ui32 = Pseudorandom.Next.NextUInt32Ranged(0, 78902);
        ui32 = Pseudorandom.Next.NextUInt32Ranged(92, 78902);
        ui32 = Pseudorandom.Next.NextUInt32Ranged(1, 78902);
        ui32 = Pseudorandom.Next.NextUInt32Ranged(92, 78902);
        i64 = Pseudorandom.Next.NextInt64Ranged(0, 48902432L);
        i64 = Pseudorandom.Next.NextInt64Ranged(-1849302423554L, 48902432L);
        i64 = Pseudorandom.Next.NextInt64Ranged(1, 48902432L);
        i64 = Pseudorandom.Next.NextInt64Ranged(-1849302423554L, 48902432L);
        i64 = Pseudorandom.Next.NextInt64SignedRanged(0, 48902432L);
        i64 = Pseudorandom.Next.NextInt64SignedRanged(-1849302423554L, 48902432L);
        i64 = Pseudorandom.Next.NextInt64SignedRanged(1, 48902432L);
        i64 = Pseudorandom.Next.NextInt64SignedRanged(-1849302423554L, 48902432L);
        ui64 = Pseudorandom.Next.NextUInt64Ranged(0, 57890234324L);
        ui64 = Pseudorandom.Next.NextUInt64Ranged(5434L, 57890234324L);
        ui64 = Pseudorandom.Next.NextUInt64Ranged(1, 57890234324L);
        ui64 = Pseudorandom.Next.NextUInt64Ranged(5434L, 57890234324L);
        ui64 = Pseudorandom.Next.NextUInt64Ranged(5434L, 5434L);
        byte[] bytes = new byte[100];
        Pseudorandom.Next.NextBytes(bytes);
        Pseudorandom.Next.NextBytes(bytes, 50, 75);
        Pseudorandom.Next.NextBytes(bytes, 10, 50);
        Pseudorandom.Next.NextBytes(bytes.AsSpan());
        Pseudorandom.Next.NextBytes(bytes.AsSpan(), 50, 75);
        Pseudorandom.Next.NextBytes(bytes.AsSpan(), 10, 50);
    }
    [TestMethod]
    public void PseudorandomSeededRand()
    {
        for (int seed = 0; seed < 4892; seed += 17)
        {
            Pseudorandom rand = (seed == 0) ? new Pseudorandom() : new Pseudorandom(seed - 1);
            Pseudorandom clone = rand.Clone();
            Assert.AreEqual(rand.NextInt32Signed, clone.NextInt32Signed);
            Assert.AreEqual(rand.NextInt64Signed, clone.NextInt64Signed);
            Assert.AreEqual(rand.NextBoolean, clone.NextBoolean);
            Assert.AreEqual(rand.NextDouble, clone.NextDouble);
            Assert.AreEqual(rand.NextGuid, clone.NextGuid);
            Assert.AreEqual(rand.NextInt32Signed, clone.NextInt32Signed);
            Assert.AreEqual(rand.NextInt64Signed, clone.NextInt64Signed);
            Assert.AreEqual(rand.NextSignMultiplier, clone.NextSignMultiplier);
            Assert.AreEqual(rand.NextUInt32, clone.NextUInt32);
            Assert.AreEqual(rand.NextUInt64, clone.NextUInt64);
            Assert.AreEqual(rand.NextInt32UsuallySmall, clone.NextInt32UsuallySmall);
            Assert.AreEqual(rand.NextInt64SignedUsuallySmall, clone.NextInt64SignedUsuallySmall);
            Assert.AreEqual(rand.GetHashCode(), clone.GetHashCode());
            Assert.AreEqual(rand.NextEnum(typeof(NormalEnum)), clone.NextEnum(typeof(NormalEnum)));
            Assert.AreEqual(rand.NextEnum<FlagsEnum>(), clone.NextEnum<FlagsEnum>());
            Assert.AreEqual(rand.NextInt32Ranged(54789), clone.NextInt32Ranged(54789));
            Assert.AreEqual(rand.NextInt32Ranged(54789, 285702), clone.NextInt32Ranged(54789, 285702));
            Assert.AreEqual(rand.NextInt64Ranged(8902432), clone.NextInt64Ranged(8902432));
            Assert.AreEqual(rand.NextInt64Ranged(8902432, 5427890480323L), clone.NextInt64Ranged(8902432, 5427890480323L));
            Assert.IsTrue(ArrayExtensions.ValueEquals(rand.NextNewBytes(5), clone.NextNewBytes(5)));
            Assert.AreEqual(rand.NextInt32RangedUsuallySmall(2), clone.NextInt32RangedUsuallySmall(2));
            Assert.AreEqual(rand.NextInt32RangedUsuallySmall(90432, 2), clone.NextInt32RangedUsuallySmall(90432, 2));
            Assert.AreEqual(rand.NextInt64RangedUsuallySmall(2), clone.NextInt64RangedUsuallySmall(2));
            Assert.AreEqual(rand.NextInt64RangedUsuallySmall(90464, 2), clone.NextInt64RangedUsuallySmall(90464, 2));
            Assert.AreEqual(rand.ToString(), clone.ToString());
        }
    }
    [TestMethod]
    public void PseudorandomEquality()
    {
        Pseudorandom rand = new(5);
        Assert.AreEqual(new Pseudorandom(5).GetHashCode(), rand.GetHashCode());
        Assert.IsFalse(rand.Equals(this));
        Assert.IsFalse(rand.Equals(null));
        Pseudorandom clone = rand!.Clone(); // not sure how the analyzer gets confused here?  maybe it's seeing the Equals(null) above and getting confused about that
        Assert.IsTrue(rand.Equals(clone));
        Assert.IsTrue(rand.Equals((object)clone));
        Pseudorandom rand2 = new(6);
        Assert.IsFalse(rand == rand2);
        Assert.IsTrue(rand != rand2);
    }
    [TestMethod]
    public void PseudorandomSeeds()
    {
        Pseudorandom rand = new(true);
        int matches = 0;
        for (int attempt = 0; attempt < 10; ++attempt)
        {
            matches += (new Pseudorandom(true) == rand) ? 1 : 0;
            System.Threading.Thread.Sleep(15);
        }
        Assert.IsLessThan(2, matches); // there is some randomness due to the time factor integrated into the global seed generator, which could cause the seeds to be the same in rare cases

        Assert.AreNotEqual(new Pseudorandom(false), rand);
    }
    [TestMethod]
    public void PseudorandomExceptions()
    {
        Pseudorandom rand = new(false);
        Assert.Throws<ArgumentNullException>(() => rand.NextEnum(null!));
        Assert.Throws<ArgumentNullException>(() => rand.NextBytes(null!, 1));
        Assert.Throws<ArgumentException>(() => rand.NextInt32SignedRangedUsuallySmall(10, 5));
        Assert.Throws<ArgumentException>(() => rand.NextInt64SignedRangedUsuallySmall(10, 5));
        Assert.Throws<ArgumentException>(() => rand.NextEnum(typeof(int)));
    }
    [TestMethod]
    public void PseudorandomUsuallyVerySmall()
    {
        int loops = 1000;
        Pseudorandom rand;

        rand = new Pseudorandom(4387617);
        for (int loop = 0; loop < loops; ++loop)
        {
            uint ui = rand.NextUInt32RangedUsuallySmall(uint.MaxValue, 37);
            ulong ul = rand.NextUInt64RangedUsuallySmall(uint.MaxValue, 67);
        }
    }
    [TestMethod]
    public void PseudorandomSignedAlwaysNegative()
    {
        int loops = 10000;
        Pseudorandom rand;

        rand = new Pseudorandom(4387617);
        for (int loop = 0; loop < loops; ++loop)
        {
            int i = rand.NextInt32SignedRangedUsuallySmall(int.MinValue, -1);
            Assert.IsLessThan(0, i);
            long l = rand.NextInt64SignedRangedUsuallySmall(long.MinValue, -1);
            Assert.IsLessThan(0, l);
        }
    }
    [TestMethod]
    public void PseudorandomSignedAlwaysPositive()
    {
        int loops = 10000;
        Pseudorandom rand;

        rand = new Pseudorandom(4387617);
        for (int loop = 0; loop < loops; ++loop)
        {
            int i = rand.NextInt32SignedRangedUsuallySmall(1, int.MaxValue);
            Assert.IsGreaterThan(0, i);
            long l = rand.NextInt64SignedRangedUsuallySmall(1, long.MaxValue);
            Assert.IsGreaterThan(0, l);
        }
    }
    [TestMethod]
    public void PseudorandomNullReferences()
    {
        Pseudorandom a = new(0);
        Pseudorandom b = new(0);
        Pseudorandom c = new(1);
        Pseudorandom n = null!;
        Assert.IsTrue(a == b);
        Assert.IsFalse(a == c);
        Assert.IsFalse(a == n);
        Assert.IsFalse(n == a);
        Assert.IsTrue(n == null);
        Assert.IsFalse(a != b);
        Assert.IsTrue(a != c);
        Assert.IsFalse(n != null);
        Assert.IsTrue(a != n);
        Assert.IsTrue(n != a);
    }
    [TestMethod]
    public void PseudorandomBytesVaryInEveryPosition()
    {
        // each position of a 16-byte block, filled 1,000 times, takes on many values; before every eight bytes came from one 64-bit draw, bytes four through seven of every eight were always zero
        const int Blocks = 1000;
        HashSet<byte>[] arrayValues = [.. Enumerable.Range(0, 16).Select(_ => new HashSet<byte>())];
        HashSet<byte>[] spanValues = [.. Enumerable.Range(0, 16).Select(_ => new HashSet<byte>())];
        HashSet<byte>[] guidValues = [.. Enumerable.Range(0, 16).Select(_ => new HashSet<byte>())];
        Pseudorandom rand = new(4387617);
        byte[] block = new byte[16];
        for (int loop = 0; loop < Blocks; ++loop)
        {
            rand.NextBytes(block);
            for (int position = 0; position < 16; ++position) arrayValues[position].Add(block[position]);
            rand.NextBytes(block.AsSpan());
            for (int position = 0; position < 16; ++position) spanValues[position].Add(block[position]);
            byte[] guid = rand.NextGuid.ToByteArray();
            for (int position = 0; position < 16; ++position) guidValues[position].Add(guid[position]);
        }
        for (int position = 0; position < 16; ++position)
        {
            // 1,000 uniform bytes cover about 251 of the 256 values; 200 is far below that, and far above the one value a constant byte takes
            Assert.IsGreaterThan(200, arrayValues[position].Count, $"array position {position}");
            Assert.IsGreaterThan(200, spanValues[position].Count, $"span position {position}");
            Assert.IsGreaterThan(200, guidValues[position].Count, $"guid position {position}");
        }
    }
    [TestMethod]
    public void PseudorandomBytesUseAllOfEachDraw()
    {
        // the bytes are each 64-bit draw, low byte first, so a seed's bytes are pinned to its NextUInt64 values
        Pseudorandom bytesSource = new(4387617);
        Pseudorandom valuesSource = bytesSource.Clone();
        byte[] bytes = bytesSource.NextNewBytes(20);
        for (int offset = 0; offset < bytes.Length; offset += 8)
        {
            ulong value = valuesSource.NextUInt64;
            for (int position = offset; position < Math.Min(offset + 8, bytes.Length); ++position)
            {
                Assert.AreEqual((byte)(value >> (8 * (position - offset))), bytes[position], $"position {position}");
            }
        }
        Assert.AreEqual(valuesSource, bytesSource);
    }
    [TestMethod]
    public void PseudorandomNextSeedsAreDistinctInATightLoop()
    {
        // seeds drawn back to back used to repeat whenever the time and the counter they were made from stepped together
        const int Calls = 1000;
        HashSet<Pseudorandom> fromNext = [];
        HashSet<Pseudorandom> fromConstructor = [];
        for (int call = 0; call < Calls; ++call)
        {
            fromNext.Add(Pseudorandom.Next);
            fromConstructor.Add(new Pseudorandom(true));
        }
        Assert.HasCount(Calls, fromNext);
        Assert.HasCount(Calls, fromConstructor);
    }
    [TestMethod]
    public void PseudorandomNextSeedsComeFromTheAmbientSeedSource()
    {
        CountingSeedSource source = new(4387617);
        using (new ScopedLocalServiceOverride<IAmbientPseudorandomSeedSource>(source))
        {
            Assert.AreEqual(new Pseudorandom(4387617L), Pseudorandom.Next);
            Assert.AreEqual(new Pseudorandom(4387618L), new Pseudorandom(true));
            Assert.AreEqual(new Pseudorandom(4387619L).NextUInt64, Pseudorandom.Next.NextUInt64);
            Assert.AreEqual(new Pseudorandom(false), new Pseudorandom());   // a zero seed asks no source
        }
        Assert.AreEqual(3, source.Calls);
        // with the source gone, seeds come from the global stream again
        Assert.AreNotEqual(new Pseudorandom(4387620L), Pseudorandom.Next);
    }
    private sealed class CountingSeedSource : IAmbientPseudorandomSeedSource
    {
        private long _nextSeed;         // interlocked
        private int _calls;             // interlocked

        public CountingSeedSource(long firstSeed)
        {
            _nextSeed = firstSeed - 1;
        }
        public int Calls => _calls;
        public long NextSeed()
        {
            System.Threading.Interlocked.Increment(ref _calls);
            return System.Threading.Interlocked.Increment(ref _nextSeed);
        }
    }
}
