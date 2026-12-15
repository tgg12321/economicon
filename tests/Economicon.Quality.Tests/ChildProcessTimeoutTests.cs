// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The timeouts of the programs tests start, and the one place a hosted runner lengthens them: the variable the
/// CI workflow sets. Wherever it is unset, as on the owner's PC, every timeout is the one its test names.
/// </summary>
public class ChildProcessTimeoutTests
{
    private static readonly TimeSpan OneMinute = TimeSpan.FromMinutes(1);

    [TestCase(null)]
    [TestCase("")]
    public void Of_WithNoScaleNamed_IsTheTimeoutItself(string? unset)
    {
        Assert.That(ChildProcessTimeout.Of(OneMinute, unset), Is.EqualTo(OneMinute));
    }

    [TestCase("3", 180)]
    [TestCase("2.5", 150)]
    public void Of_WithAScaleNamed_IsTheTimeoutThatManyTimesOver(string scale, int seconds)
    {
        Assert.That(ChildProcessTimeout.Of(OneMinute, scale), Is.EqualTo(TimeSpan.FromSeconds(seconds)));
    }

    // A scale that is not a positive number would make every wait zero, negative or endless, or quietly
    // leave the runner at the owner's timeouts, which is what it was set to change.
    [TestCase("0")]
    [TestCase("-2")]
    [TestCase("three")]
    [TestCase("2,5")]
    [TestCase("NaN")]
    [TestCase("Infinity")]
    public void Of_WithAScaleThatIsNoPositiveNumber_SaysSoAndNamesTheVariable(string scale)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => ChildProcessTimeout.Of(OneMinute, scale));

        Assert.That(refused.Message, Does.Contain(ChildProcessTimeout.Variable).And.Contain($"'{scale}'"));
    }
}
