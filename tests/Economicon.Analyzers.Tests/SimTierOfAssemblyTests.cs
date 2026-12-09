// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Every determinism rule applies only to simulation assemblies, which it learns from the tier stamp on the
/// assembly being compiled. These tests are that reading.
/// </summary>
public class SimTierOfAssemblyTests
{
    private const string OneType = """
        namespace Scratch;

        public static class Fixture
        {
            public static long Settle(long amount) => amount;
        }
        """;

    [TestCase("L")]
    [TestCase("A")]
    public void Of_ACompilationStampedWithATier_IsThatTiersName(string tier)
    {
        var stamped = StampedCompilation.Of(OneType, tier);

        Assert.That(SimTierOfAssembly.Of(stamped), Is.EqualTo(tier));
    }

    [Test]
    public void Of_ACompilationWithNoStamp_IsNull()
    {
        var unstamped = StampedCompilation.Of(OneType, tier: null);

        Assert.That(SimTierOfAssembly.Of(unstamped), Is.Null);
    }
}
