// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

public class PackVersionTests
{
    [TestCase("0.0.0", 0, 0, 0)]
    [TestCase("1.2.3", 1, 2, 3)]
    [TestCase("10.20.30", 10, 20, 30)]
    [TestCase("999999999.0.1", 999_999_999, 0, 1)]
    public void TryRead_MajorMinorPatch_GivesThoseThreeNumbers(string text, int major, int minor, int patch)
    {
        Assert.That(PackVersion.TryRead(text, out var version), Is.True);
        Assert.That((version.Major, version.Minor, version.Patch), Is.EqualTo((major, minor, patch)));
    }

    [TestCase("")]
    [TestCase("1")]
    [TestCase("1.2")]
    [TestCase("1.2.3.4")]
    [TestCase("v1.2.3")]
    [TestCase("1.2.3-beta")]      // pre-release: semver clause 11 orders these, and nothing here needs that order
    [TestCase("1.2.3+build.5")]   // build metadata: semver says it is ignored in precedence, so two versions would tie
    [TestCase("01.2.3")]          // a leading zero: semver's <numeric identifier> forbids one
    [TestCase("1.02.3")]
    [TestCase("1.2.03")]
    [TestCase("-1.2.3")]
    [TestCase("1.2.-3")]
    [TestCase(" 1.2.3")]
    [TestCase("1.2.3 ")]
    [TestCase("1..3")]
    [TestCase("1.2.")]
    [TestCase("1.2.x")]
    [TestCase("1000000000.0.0")]  // ten digits: past the limit, so no part can overflow while being read
    public void TryRead_NotMajorMinorPatch_IsRefused(string text)
    {
        Assert.That(PackVersion.TryRead(text, out _), Is.False);
    }

    [Test]
    public void ToString_AVersion_PrintsMajorMinorPatch()
    {
        Assert.That(new PackVersion(1, 20, 300).ToString(), Is.EqualTo("1.20.300"));
    }

    [Test]
    public void TryRead_TheTextAVersionPrints_GivesAnEqualVersion()
    {
        Assert.That(PackVersion.TryRead(new PackVersion(4, 5, 6).ToString(), out var read), Is.True);
        Assert.That(read, Is.EqualTo(new PackVersion(4, 5, 6)));
    }

    [Test]
    public void Constructor_ANegativePart_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PackVersion(1, -1, 0));
    }

    // Major, then minor, then patch, each numerically (semver clause 11), so 1.2.10 is after 1.2.9.
    [TestCase(1, 0, 0, 2, 0, 0)]
    [TestCase(1, 2, 0, 1, 3, 0)]
    [TestCase(1, 2, 9, 1, 2, 10)]
    [TestCase(1, 9, 9, 2, 0, 0)]
    public void CompareTo_TheLowerVersion_IsBeforeTheHigherOne(
        int aMajor, int aMinor, int aPatch, int bMajor, int bMinor, int bPatch)
    {
        var lower = new PackVersion(aMajor, aMinor, aPatch);
        var higher = new PackVersion(bMajor, bMinor, bPatch);

        Assert.That(lower.CompareTo(higher), Is.LessThan(0));
        Assert.That(higher.CompareTo(lower), Is.GreaterThan(0));
    }

    [Test]
    public void CompareTo_TheSameVersion_IsEqual()
    {
        Assert.That(new PackVersion(1, 2, 3).CompareTo(new PackVersion(1, 2, 3)), Is.Zero);
    }
}
