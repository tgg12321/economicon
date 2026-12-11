// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The one notation a pack writes versions in, for the game versions it works with and for the versions of
/// another pack a dependency needs: the bracket notation NuGet documents, where a square bracket includes
/// the bound, a round one excludes it and a missing bound is open. A range no version could match is refused
/// here, where it is written, rather than at every game that loads the pack.
/// </summary>
public class PackVersionRangeTests
{
    [TestCase("[1.0.0,2.0.0]", "1.0.0", true)]
    [TestCase("[1.0.0,2.0.0]", "2.0.0", true)]
    [TestCase("[1.0.0,2.0.0]", "1.5.0", true)]
    [TestCase("[1.0.0,2.0.0]", "0.9.9", false)]
    [TestCase("[1.0.0,2.0.0]", "2.0.1", false)]
    [TestCase("(1.0.0,2.0.0)", "1.0.0", false)]
    [TestCase("(1.0.0,2.0.0)", "2.0.0", false)]
    [TestCase("(1.0.0,2.0.0)", "1.0.1", true)]
    [TestCase("[1.0.0,2.0.0)", "1.0.0", true)]
    [TestCase("[1.0.0,2.0.0)", "2.0.0", false)]
    [TestCase("(1.0.0,2.0.0]", "1.0.0", false)]
    [TestCase("(1.0.0,2.0.0]", "2.0.0", true)]
    [TestCase("[1.2.0,)", "1.2.0", true)]
    [TestCase("[1.2.0,)", "99.0.0", true)]
    [TestCase("[1.2.0,)", "1.1.9", false)]
    [TestCase("(1.2.0,)", "1.2.0", false)]
    [TestCase("(,2.0.0]", "0.0.1", true)]
    [TestCase("(,2.0.0]", "2.0.0", true)]
    [TestCase("(,2.0.0]", "2.0.1", false)]
    [TestCase("(,2.0.0)", "2.0.0", false)]
    [TestCase("[1.2.3]", "1.2.3", true)]
    [TestCase("[1.2.3]", "1.2.4", false)]
    [TestCase("(,)", "0.0.0", true)]
    [TestCase("(,)", "7.8.9", true)]
    [TestCase("[1.0.0,1.0.0]", "1.0.0", true)]
    [TestCase("[1.0.0,1.0.0]", "1.0.1", false)]
    [TestCase("(1.0.0,1.0.2)", "1.0.1", true)]
    [TestCase("(1.0.0,1.0.2)", "1.0.0", false)]
    [TestCase("(1.0.0,1.0.2)", "1.0.2", false)]
    [TestCase("(1.0.0,1.1.0)", "1.0.1", true)]
    [TestCase("(1.0.999999999,1.1.1)", "1.1.0", true)]
    [TestCase("(1.0.999999999,1.1.1)", "1.0.999999999", false)]
    public void Allows_AVersionInsideOrOutsideTheRange_SaysWhich(string range, string version, bool allowed)
    {
        Assert.That(PackVersionRange.TryRead(range, out var read), Is.True, range);
        Assert.That(PackVersion.TryRead(version, out var running), Is.True, version);

        Assert.That(read.Allows(running), Is.EqualTo(allowed));
    }

    [TestCase("")]
    [TestCase("1.0.0")]              // a bare version: a minimum and an exact pin read the same, so brackets are required
    [TestCase(">=1.0.0")]
    [TestCase("[1.0.0")]
    [TestCase("1.0.0]")]
    [TestCase("[1.0.0,2.0.0")]
    [TestCase("[1.0.0,2.0.0]]")]
    [TestCase("(1.0.0)")]            // NuGet's own table lists this form as invalid
    [TestCase("[]")]
    [TestCase("[,]")]                // an exact pin with no version to pin to
    [TestCase("[1.0.0,2.0.0,3.0.0]")]
    [TestCase("[1.0,2.0]")]          // each bound is a full major.minor.patch
    [TestCase("[2.0.0,1.0.0]")]      // the low bound is above the high one, so no version could match
    [TestCase("(2.0.0,1.0.0)")]
    [TestCase("[1.0.0,1.0.0)")]      // excludes its own only version, so no version could match
    [TestCase("(1.0.0,1.0.0]")]
    [TestCase("(1.0.0,1.0.0)")]
    [TestCase("(1.0.0,1.0.1)")]      // both bounds excluded with no version between them: a part is a whole number
    [TestCase("(1.0.999999999,1.1.0)")]   // a part is as large as a part may be, so the next version is the high bound
    [TestCase("(999999999.999999999.999999999,)")]   // no version is above the largest version there is
    [TestCase("(,0.0.0)")]           // no version is below the smallest version there is
    [TestCase("[ 1.0.0,2.0.0]")]
    [TestCase("[1.0.0, 2.0.0]")]
    public void TryRead_NotARangeOrARangeNoVersionCouldMatch_IsRefused(string text)
    {
        Assert.That(PackVersionRange.TryRead(text, out _), Is.False);
    }

    [TestCase("[1.0.0,2.0.0]")]
    [TestCase("[1.0.0,2.0.0)")]
    [TestCase("(1.0.0,2.0.0]")]
    [TestCase("(1.0.0,2.0.0)")]
    [TestCase("[1.2.0,)")]
    [TestCase("(,2.0.0]")]
    [TestCase("[1.2.3]")]
    [TestCase("(,)")]
    [TestCase("[1.0.0,1.0.0]")]
    [TestCase("(1.0.0,1.0.2)")]
    [TestCase("(1.0.0,1.1.0)")]
    public void ToString_TheTextARangeWasReadFrom_PrintsThatTextAgain(string text)
    {
        Assert.That(PackVersionRange.TryRead(text, out var range), Is.True);

        Assert.That(range.ToString(), Is.EqualTo(text));
    }

    [Test]
    public void Allows_TheDefaultRange_AllowsNoVersionAtAll()
    {
        Assert.That(default(PackVersionRange).Allows(new PackVersion(1, 0, 0)), Is.False);
    }
}
