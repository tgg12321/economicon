// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// An action declares the stores it reads and writes, and a world that checks holds it to them whoever ran
/// it: the command step or a system of its own (design section 4.4). Its validation reads the world and
/// changes nothing, its apply step touches only what the action declared, and a system that runs it has to
/// have declared the writes the action makes. Every world checks unless the host that builds it says not
/// to, so these tests see the check in a Debug and in a Release test run alike.
/// </summary>
public class WorldActionAccessTests
{
    private const string Absent = "b:absent";
    private const string Chunking = "b:chunking";
    private const string Keeping = "b:keeping";
    private const int Elements = 8;
    private const int ChunkSize = 4;

    /// <summary>
    /// The engine's command step declares what the world's actions declared, because it is the step that
    /// runs them. The bug this catches is that step being named for a store one action got wrong, which
    /// would leave a mod author with nothing of their own in the message.
    /// </summary>
    [Test]
    public void Build_WithAnActionThatDeclaresAStoreNoModuleRegistered_FailsNamingTheActionAndTheStore()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new ActingModule((_, _) => new TouchingAction(), writes: [Absent])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            failure.Message,
            Does.Contain($"'{ActingModule.Act}'").And.Contain($"'{Absent}'").And.Contain("writes"));
    }

    /// <summary>
    /// Validation runs against the state when the command applies and leaves it as it found it: a peer whose
    /// validation wrote a store would reach a different state from one whose command was rejected first.
    /// The bug this catches is validation granted its action's writes.
    /// </summary>
    [Test]
    public void Advance_WhenAnActionsValidationWritesAStore_FailsNamingTheActionAndTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build([new ActingModule((ledger, _) =>
            new TouchingAction(validate: (in SystemContext _) => Write(ledger)))]);
        Act(world, tick: 0);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(
            failure.Message,
            Does.Contain($"'{ActingModule.Act}'").And.Contain($"'{ActingModule.Ledger}'").And.Contain("Validation"));
    }

    /// <summary>
    /// The bug this catches is an action granted every store its step declared: the command step declares
    /// what all the actions of the world declared, so an action would reach another action's stores through
    /// it, and a store would be written in a tick no declaration of its own named.
    /// </summary>
    [Test]
    public void Advance_WhenAnActionWritesAStoreItDidNotDeclare_FailsNamingTheActionAndTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build([new ActingModule((_, vault) =>
            new TouchingAction(apply: (in SystemContext _) => Write(vault)))]);
        Act(world, tick: 0);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(
            failure.Message,
            Does.Contain($"'{ActingModule.Act}'").And.Contain($"'{ActingModule.Vault}'").And.Contain("writes"));
    }

    /// <summary>
    /// An undeclared read is the same mistake as an undeclared write: what an action reads decides where its
    /// step may run among the tick's systems.
    /// </summary>
    [Test]
    public void Advance_WhenAnActionReadsAStoreItDidNotDeclare_FailsNamingTheActionAndTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build([new ActingModule((_, vault) =>
            new TouchingAction(validate: (in SystemContext _) => Read(vault)))]);
        Act(world, tick: 0);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(
            failure.Message,
            Does.Contain($"'{ActingModule.Act}'").And.Contain($"'{ActingModule.Vault}'").And.Contain("reads"));
    }

    /// <summary>
    /// A system reaches as far as the actions it runs: the bug this catches is a system that writes a store
    /// through an action without having declared it, which would leave the schedule free to run it beside a
    /// system that reads the same store.
    /// </summary>
    [Test]
    public void Run_CalledByASystemThatDidNotDeclareTheActionsWrite_FailsNamingTheSystemTheActionAndTheStore()
    {
        using var host = new WorldHost();
        var (world, _) = Commands.CallingWorld(host, new Posting(Row: 0, Amount: 1), writes: []);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(
            failure.Message,
            Does.Contain($"'{Commands.Caller}'").And.Contain($"'{PostingsModule.Post}'")
                .And.Contain($"'{PostingsModule.Ledger}'"));
    }

    /// <summary>
    /// Chunks run on several threads in no fixed order, so an action run from one would change the world in
    /// whichever order the threads happened to go, and two machines would part. A system runs its actions on
    /// its own thread, as it records its spawns and removals there (m1-jobs).
    /// </summary>
    [TestCase(1)]
    [TestCase(8)]
    public void Run_CalledFromInsideAChunk_FailsNamingTheSystemAndTheAction(int threads)
    {
        using var host = new WorldHost(threads: threads, chunkSize: ChunkSize);
        var world = host.Build([new PostingsModule((_, post) =>
        [
            new SystemDeclaration(new NamespacedId(Chunking), SystemPhase.Update, new ContextSystem(
                (in SystemContext context) => context.Jobs.Run(
                    new Calling(context, post), Elements, ChunkSize)))
            {
                Writes = [new NamespacedId(PostingsModule.Ledger)],
            },
        ])]);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(
            failure.Message,
            Does.Contain($"'{Chunking}'").And.Contain($"'{PostingsModule.Post}'").And.Contain("inside a chunk"));
    }

    /// <summary>
    /// One action at a time: the world's check narrows what may be touched to the action that is running, so
    /// an action run from inside another would be held to the wrong declarations.
    /// </summary>
    [Test]
    public void Run_CalledByAnActionThatIsApplying_FailsNamingBothActions()
    {
        using var host = new WorldHost();
        WorldAction<Posting>? nested = null;
        var acting = new ActingModule((_, _) => new TouchingAction(apply: (in SystemContext context) =>
            nested!.Run(in context, new Posting(Row: 0, Amount: 1))));
        var world = host.Build([acting]);

        // The action exists only once the world is built, so the call it makes is set here and not before.
        nested = acting.Made;
        Act(world, tick: 0);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain($"'{ActingModule.Act}'").And.Contain("already running"));
    }

    /// <summary>
    /// An action changes the world only inside the run of a system that declared its writes: between two
    /// ticks nothing is running, and a host that could run one would write a store no tick accounted for.
    /// </summary>
    [Test]
    public void Run_CalledBetweenTwoTicks_FailsSayingAnActionRunsInsideASystem()
    {
        using var host = new WorldHost();
        SystemContext kept = default;
        var postings = new PostingsModule((_, post) =>
        [
            new SystemDeclaration(new NamespacedId(Keeping), SystemPhase.Update, new ContextSystem(
                (in SystemContext context) => kept = context)),
        ]);
        var world = host.Build([postings]);
        world.Advance();

        var failure = Assert.Throws<InvalidOperationException>(
            () => postings.Action!.Run(in kept, new Posting(Row: 0, Amount: 1)));

        Assert.That(
            failure.Message, Does.Contain($"'{PostingsModule.Post}'").And.Contain("no system is running"));
    }

    private static void Act(World world, long tick) =>
        world.Submit(
            new NamespacedId(ActingModule.Act),
            playerSlot: 0,
            tick,
            sequence: 0,
            new Posting(Row: 0, Amount: 1),
            Posting.Write);

    private static void Write(TableStore store) => store.Write<long>(ActingModule.Column)[0] = 1;

    private static long Read(TableStore store) => store.Read<long>(ActingModule.Column)[0];

    // A parallel call whose every chunk runs the action, which is what a system may not do.
    private sealed class Calling(SystemContext context, WorldAction<Posting> action) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk) =>
            action.Run(in context, new Posting(Row: 0, Amount: 1));
    }
}
