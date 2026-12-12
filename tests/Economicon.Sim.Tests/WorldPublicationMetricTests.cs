// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world with publications says about its own copy, on its metric sampler: how long the copy took,
/// how many rows and bytes it handed over, and how many times the sim side waited to hand them over
/// (work/m4-publication/goal.md, *Done when*, item 7). Any world whose modules registered a publication
/// shows them, so a host reads the frame's promise off the world rather than out of a benchmark.
/// </summary>
public class WorldPublicationMetricTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;

    // What a row of PublishedPlace costs: an entity, two places and a count, padded to eight.
    private const int RowBytes = 24;

    // What one reading of the host's clock moves it on by, in its own units of a microsecond, so the copy's
    // span is exactly one step and the test owns the number rather than measuring the machine.
    private const long ClockStep = 3;
    private const long StepNanoseconds = ClockStep * 1_000;

    private static readonly NamespacedId Moving = new("places:moving-view");

    [Test]
    public void Advance_WithAViewSubscribed_SamplesTheRowsAndTheBytesTheCopyHandedOver()
    {
        using var host = new WorldHost(clockStep: ClockStep);
        var world = host.Build([new PlacesModule()]);
        world.Subscribe(PlacesModule.View, APublication(previousValues: false));

        world.Advance();

        Assert.That(TheTicksSampleOf(host, World.PublicationRowSeries), Is.EqualTo(PlacesModule.Rows));
        Assert.That(
            TheTicksSampleOf(host, World.PublicationByteSeries),
            Is.EqualTo(PlacesModule.Rows * RowBytes));
    }

    [Test]
    public void Advance_WithAViewSubscribed_SamplesWhatTheCopyTook()
    {
        using var host = new WorldHost(clockStep: ClockStep);
        var world = host.Build([new PlacesModule()]);
        world.Subscribe(PlacesModule.View, APublication(previousValues: false));

        world.Advance();

        Assert.That(
            TheTicksSampleOf(host, World.PublicationCopyNanosecondSeries),
            Is.EqualTo(StepNanoseconds));
    }

    [Test]
    public void Advance_WithAViewSubscribed_SamplesASimSideWaitCountOfZero()
    {
        using var host = new WorldHost(clockStep: ClockStep);
        var world = host.Build([new PlacesModule()]);
        world.Subscribe(PlacesModule.View, APublication(previousValues: false));

        world.Advance();

        Assert.That(TheTicksSampleOf(host, World.PublicationSimWaitSeries), Is.Zero);
    }

    [Test]
    public void Advance_WithNoViewSubscribed_SamplesNoRowsAndNoBytesButStillTheTimeOfTheStep()
    {
        using var host = new WorldHost(clockStep: ClockStep);
        var world = host.Build([new PlacesModule()]);

        world.Advance();

        Assert.That(TheTicksSampleOf(host, World.PublicationRowSeries), Is.Zero);
        Assert.That(TheTicksSampleOf(host, World.PublicationByteSeries), Is.Zero);
        Assert.That(
            TheTicksSampleOf(host, World.PublicationCopyNanosecondSeries),
            Is.EqualTo(StepNanoseconds));
    }

    [Test]
    public void Advance_AfterAViewUnsubscribed_SamplesNoRowsAndNoBytesAgain()
    {
        using var host = new WorldHost(clockStep: ClockStep);
        var world = host.Build([new PlacesModule()]);
        world.Subscribe(PlacesModule.View, APublication(previousValues: false));
        world.Advance();
        world.Unsubscribe(PlacesModule.View);

        world.Advance();

        Assert.That(TheTicksSampleOf(host, World.PublicationRowSeries), Is.Zero);
        Assert.That(TheTicksSampleOf(host, World.PublicationByteSeries), Is.Zero);
    }

    [Test]
    public void Advance_WithAPublicationOfPreviousValues_SamplesTheBytesOfBothHalves()
    {
        using var host = new WorldHost(clockStep: ClockStep);
        var world = host.Build(
            [new PlacesModule(), ViewingModule.Of("places:moving", Moving, previousValues: true)]);
        world.Subscribe(Moving, APublication(previousValues: true));

        world.Advance();

        Assert.That(
            TheTicksSampleOf(host, World.PublicationByteSeries),
            Is.EqualTo(PlacesModule.Rows * RowBytes * 2));
    }

    [Test]
    public void Metrics_OfAWorldWhoseModulesRegisteredNoPublication_HaveNoCopySeries()
    {
        using var host = new WorldHost(clockStep: ClockStep);
        var world = host.Build([new CountingModule()]);

        world.Advance();

        Assert.That(SeriesNamesOf(host), Does.Not.Contain(World.PublicationCopyNanosecondSeries));
        Assert.That(SeriesNamesOf(host), Does.Not.Contain(World.PublicationRowSeries));
    }

    private static Publication<PublishedPlace> APublication(bool previousValues) =>
        new(
            new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows, previousValues),
            new PublishedPlaceWriter());

    // The latest tick's value of one series: every one of these records once a tick, so the newest sample is
    // what the tick just run left.
    private static long TheTicksSampleOf(WorldHost host, string series)
    {
        var samples = Commands.SamplesOf(host, series);
        return samples[^1];
    }

    private static string[] SeriesNamesOf(WorldHost host)
    {
        var names = new string[host.Metrics.SeriesCount];
        for (var series = 0; series < names.Length; series++)
        {
            names[series] = host.Metrics.GetSeriesName(series);
        }

        return names;
    }
}
