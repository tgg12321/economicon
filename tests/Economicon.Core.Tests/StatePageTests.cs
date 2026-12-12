// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// How much of a store one answer may carry: the page size and read limit the host passes in, and the page a
/// caller asks for inside them (work/m2-queries-watches/goal.md, "Bounded output").
/// </summary>
public class StatePageTests
{
    private const int DefaultPageSize = 20;
    private const int LargestPageSize = 500;

    private static readonly StateLimits Limits = StateLimits.Of(DefaultPageSize, LargestPageSize);

    [Test]
    public void FirstPage_TheHostsLimits_StartsAtTheFirstRowWithTheDefaultPageSize()
    {
        var page = Limits.FirstPage;

        Assert.That(page.From, Is.EqualTo(0));
        Assert.That(page.Size, Is.EqualTo(DefaultPageSize));
    }

    [Test]
    public void Of_NoLimitOfItsOwn_TakesTheHostsDefaultPageSize() =>
        Assert.That(StatePage.Of(Limits, from: 7, limit: null).Size, Is.EqualTo(DefaultPageSize));

    [Test]
    public void Of_ACallersOwnLimit_TakesItOverTheDefault() =>
        Assert.That(StatePage.Of(Limits, from: 0, limit: 3).Size, Is.EqualTo(3));

    [Test]
    public void Of_ACallersLimitAtTheHostsReadLimit_TakesIt() =>
        Assert.That(StatePage.Of(Limits, from: 0, limit: LargestPageSize).Size, Is.EqualTo(LargestPageSize));

    [Test]
    public void Of_ARowToStartFrom_StartsThere() =>
        Assert.That(StatePage.Of(Limits, from: 41, limit: null).From, Is.EqualTo(41));

    // A caller that could ask for more than the host allows could read a whole store in one answer, which is
    // what the bound is for.
    [Test]
    public void Of_ALimitAboveTheHostsReadLimit_IsRefusedNamingBoth()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => StatePage.Of(Limits, from: 0, limit: LargestPageSize + 1));

        Assert.That(refusal!.ParamName, Is.EqualTo("limit"));
        Assert.That(refusal.Message, Does.Contain("501").And.Contain("500"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Of_ALimitOfNoRowsAtAll_IsRefusedNamingIt(int limit)
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => StatePage.Of(Limits, from: 0, limit));

        Assert.That(refusal!.ParamName, Is.EqualTo("limit"));
    }

    // The token that asks for the next page is a row number, and no row comes before the first.
    [Test]
    public void Of_APageTokenBeforeTheFirstRow_IsRefusedNamingIt()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => StatePage.Of(Limits, from: -1, limit: null));

        Assert.That(refusal!.ParamName, Is.EqualTo("from"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Of_ADefaultPageSizeOfNoRowsAtAll_IsRefusedNamingIt(int defaultPageSize)
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => StateLimits.Of(defaultPageSize, LargestPageSize));

        Assert.That(refusal!.ParamName, Is.EqualTo("defaultPageSize"));
    }

    // A default bigger than the read limit would hand out a page no caller is allowed to ask for.
    [Test]
    public void Of_ADefaultPageSizeAboveTheReadLimit_IsRefusedNamingBoth()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => StateLimits.Of(defaultPageSize: 50, largestPageSize: 49));

        Assert.That(refusal!.ParamName, Is.EqualTo("largestPageSize"));
        Assert.That(refusal.Message, Does.Contain("49").And.Contain("50"));
    }
}
