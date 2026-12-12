// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Where and when a sim event may be published: during the run of a system of its own world, on that
/// system's own thread, and no more of a type in one tick than the world was built to hold. Every other
/// publish fails saying so, and no event is ever dropped to make room.
/// </summary>
public class WorldEventRefusalTests
{
    private const string Publish = "a:publish";
    private const int Elements = 64;
    private const int ChunkSize = 4;

    [Test]
    public void Publish_FromAnotherThreadThanTheOneRunningTheSystem_FailsSayingSo()
    {
        using var host = new WorldHost();
        var world = host.Build([PublishingOn(posted =>
            (in SystemContext context) => OnAnotherThread(posted, in context))]);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain($"'{Publish}'").And.Contain($"'{SignalsModule.Posted}'")
            .And.Contain("another thread").And.Contain("tick 0"));
    }

    // A chunk's events would come in whichever order the threads ran, so a chunk that publishes fails the
    // same way with any number of threads (the rule spawns and removals are already held to).
    [TestCase(1)]
    [TestCase(8)]
    public void Publish_FromInsideAChunk_FailsSayingToPublishOnTheSystemsOwnThread(int threads)
    {
        using var host = new WorldHost(threads: threads, chunkSize: ChunkSize);
        var world = host.Build([PublishingOn(posted => (in SystemContext context) =>
            context.Jobs.Run(
                new InEachChunk(context, inChunk => posted.Publish(in inChunk, default)), Elements, ChunkSize))]);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain($"'{Publish}'").And.Contain("inside a chunk"));
    }

    [Test]
    public void Publish_BetweenTwoTicks_FailsSayingNoSystemOfItsWorldIsRunning()
    {
        using var host = new WorldHost();
        SystemContext seen = default;
        var signals = PublishingOn(_ => (in SystemContext context) => seen = context);
        var world = host.Build([signals]);
        world.Advance();

        var failure = Assert.Throws<InvalidOperationException>(
            () => signals.Made!.Publish(in seen, new Signal(1, 10)));

        Assert.That(failure.Message, Does.Contain($"'{SignalsModule.Posted}'").And.Contain("no system"));
    }

    // A world whose tick failed is nobody's system either: the mark the publish compares against comes off
    // whether the tick ran to the end or threw.
    [Test]
    public void Publish_AfterATickOneOfTheWorldsSystemsFailed_FailsSayingNoSystemOfItsWorldIsRunning()
    {
        using var host = new WorldHost();
        SystemContext seen = default;
        var signals = PublishingOn(_ => (in SystemContext context) =>
        {
            seen = context;
            throw new InvalidOperationException("the system's own failure");
        });
        var world = host.Build([signals]);
        Assert.Throws<InvalidOperationException>(world.Advance);

        var failure = Assert.Throws<InvalidOperationException>(
            () => signals.Made!.Publish(in seen, new Signal(1, 10)));

        Assert.That(failure.Message, Does.Contain("no system"));
    }

    [Test]
    public void Publish_WithAContextNoWorldGaveOut_FailsSayingSo()
    {
        using var host = new WorldHost();
        var signals = PublishingOn(_ => (in SystemContext _) => { });
        host.Build([signals]);

        var failure = Assert.Throws<InvalidOperationException>(
            () => signals.Made!.Publish(default, new Signal(1, 10)));

        Assert.That(failure.Message, Does.Contain($"'{SignalsModule.Posted}'").And.Contain("no world gave out"));
    }

    [Test]
    public void Publish_PastThePerTickCapacity_FailsTheTickNamingTheTypeTheSystemAndTheLimit()
    {
        const int Capacity = 3;
        using var host = new WorldHost(eventCapacity: Capacity);
        var world = host.Build([PublishingOn(posted => (in SystemContext context) =>
        {
            for (var each = 0; each <= Capacity; each++)
            {
                posted.Publish(in context, new Signal(each, each));
            }
        })]);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain($"'{Publish}'").And.Contain($"'{SignalsModule.Posted}'")
            .And.Contain("3 events").And.Contain("tick 0"));
    }

    [Test]
    public void Build_WithANegativeEventCapacity_FailsNamingTheNumber()
    {
        using var host = new WorldHost(eventCapacity: -1);
        var builder = host.Builder([PublishingOn(_ => (in SystemContext _) => { })]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("-1"));
    }

    private static SignalsModule PublishingOn(Func<WorldEvent<Signal>, ContextSystem.Act> publish) =>
        new("a:signals", posted =>
        [
            new SystemDeclaration(
                new NamespacedId(Publish), SystemPhase.Update, new ContextSystem(publish(posted))),
        ]);

    // The thread the system is running on is the only one that may publish, so a thread of the test's own
    // is refused; the refusal is carried back to the system's thread, where the test reads it.
    private static void OnAnotherThread(WorldEvent<Signal> posted, in SystemContext context)
    {
        var copy = context;
        Exception? thrown = null;
        var other = new Thread(() =>
        {
            try
            {
                posted.Publish(in copy, new Signal(1, 10));
            }
            catch (InvalidOperationException refused)
            {
                thrown = refused;
            }
        });

        other.Start();
        other.Join();
        if (thrown is not null)
        {
            throw thrown;
        }
    }

    // A job that publishes through the system's context in every chunk.
    private sealed class InEachChunk(SystemContext context, Action<SystemContext> publish) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk) => publish(context);
    }
}
