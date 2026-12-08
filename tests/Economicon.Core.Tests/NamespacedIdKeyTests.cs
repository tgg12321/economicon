// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class NamespacedIdKeyTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;

    private ulong _keySum;

    // The numbers every machine and every process must agree on: a random stream keyed by a system's ID draws
    // what these say it draws, so a change here changes every draw of every world and every saved replay.
    // Computed by the reference implementation in work/m1-rng-ids/progress.md (T3), not by this code.
    [TestCase("engine:rng-draws", 0xDF3A_0155_8352_338FUL)]
    [TestCase("engine:entity-ids", 0x71F1_194E_9028_E3AAUL)]
    [TestCase("engine:fixed-math", 0x3DD9_0CAA_B88E_0F92UL)]
    [TestCase("economicon:diag-load", 0x3D19_4DC1_3CEB_4B9EUL)]
    [TestCase("diag:system0.series0", 0x9B6B_20E2_2235_2C6DUL)]
    [TestCase("diag:system9.series9", 0xA018_4ECB_5AFF_982BUL)]
    [TestCase("testmod:pricing", 0x26B7_AD24_3457_50D5UL)]
    [TestCase("a:b", 0x364A_9222_A77B_5912UL)]
    [TestCase("my_pack-2.0:some.name_1-x", 0x5A44_065B_6BF1_9152UL)]
    public void Key_OfAnId_IsTheNumberEveryMachineAgreesOn(string text, ulong expected)
    {
        Assert.That(new NamespacedId(text).Key, Is.EqualTo(expected));
    }

    // Two names a character apart are the common case - diag:system0.series0 beside diag:system1.series0 -
    // and their streams must share nothing. A key that only xored its characters would collide on some of
    // these, and a key that kept FNV's raw output would differ in the lowest bits alone.
    [TestCase("diag:system0.series0", "diag:system1.series0")]
    [TestCase("engine:tick", "engine:tock")]
    [TestCase("a:b", "a:c")]
    [TestCase("ab:c", "a:bc")]
    public void Key_OfTwoNamesACharacterApart_DiffersInMoreThanTheLowestBits(string first, string second)
    {
        var apart = ulong.PopCount(new NamespacedId(first).Key ^ new NamespacedId(second).Key);

        Assert.That(apart, Is.GreaterThan(8));
    }

    // No text makes the default value, so it has no key: a stream keyed by it is keyed by nothing, which is
    // the same on every machine too.
    [Test]
    public void Key_OfTheDefaultId_IsZero()
    {
        Assert.That(((NamespacedId)default).Key, Is.Zero);
    }

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Key_UnderACulture_IsTheSameNumberAsUnderAnyOther(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.That(new NamespacedId("engine:rng-draws").Key, Is.EqualTo(0xDF3A_0155_8352_338FUL));
    }

    // The tick path keys its streams by the number, never by the text: reading it must not walk the
    // characters again, let alone turn them into bytes on the heap.
    [Test]
    public void Key_ReadFromAnId_AfterWarmUpAllocatesNothing()
    {
        var id = new NamespacedId("engine:rng-draws");

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => _keySum += id.Key);

        Assert.That(allocated, Is.Zero);
        Assert.That(_keySum, Is.Not.Zero);
    }

    // The runtime's own string hash is salted per process, so two processes reading the same ID would put it
    // in different buckets and a dictionary of IDs would iterate in a different order in each - which is how
    // a hash code reaches a result it must never reach. This one comes from the key instead.
    [Test]
    public void GetHashCode_OfAnId_IsTheSameNumberInEveryProcess()
    {
        const ulong key = 0xDF3A_0155_8352_338FUL;

        Assert.That(
            new NamespacedId("engine:rng-draws").GetHashCode(),
            Is.EqualTo(unchecked((int)(key ^ (key >> 32)))));
    }
}
