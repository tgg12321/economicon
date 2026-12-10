// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What a benchmark scenario hands its report about the state of the world it ran. A scenario is a mod's code
/// or a game's, so what it hands over is checked where it arrives.
/// </summary>
public class ScenarioStateHashesTests
{
    private static readonly ScenarioStoreHash[] TwoStores =
    [
        new("market:orders", 0x0123_4567_89AB_CDEF),
        new("market:prices", ulong.MaxValue),
    ];

    [Test]
    public void Constructor_AFinalHashAndStoreHashes_KeepsThemInTheOrderItWasHanded()
    {
        var hashes = new ScenarioStateHashes(0xFEDC_BA98_7654_3210, TwoStores);

        Assert.That(hashes.Final, Is.EqualTo(0xFEDC_BA98_7654_3210));
        Assert.That(hashes.Stores, Is.EqualTo(TwoStores));
    }

    [Test]
    public void Constructor_WithNoStoreHashes_ThrowsNamingThem()
    {
        Assert.That(
            () => new ScenarioStateHashes(0, null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("stores"));
    }
}
