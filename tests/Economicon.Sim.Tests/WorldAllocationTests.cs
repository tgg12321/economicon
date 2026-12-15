// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class WorldAllocationTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 10_000;

    // Enough systems to spread over all five phases with chains between them, and small enough that ten
    // thousand ticks of it run inside the fast tier's second.
    private const int Systems = 20;

    // Enough rules that a byte allocated per rule, rather than per check, shows up ten times over.
    private const int Invariants = 10;

    // Rows a system writes each tick: enough to be a real column, few enough for the fast tier.
    private const int LedgerRows = 64;

    // Sixteen chunks a call, and few enough ticks of them that eight threads meeting on a busy machine stay
    // inside the fast tier's second.
    private const int FieldRows = 256;
    private const int FieldTicks = 500;

    // Fewer than the warm-up ticks, so every measured tick records into a full trail.
    private const int HashTicksKept = 16;

    // The carts a world of entity commands keeps, the commands each of its ticks takes, and few enough
    // ticks of spawning and removing that the fast tier's second holds them.
    private const int CartsKept = 4;
    private const int CartCommandsATick = 3;
    private const int CartTicks = 2_000;

    // The events a failing tick publishes before it throws, and how many such ticks are measured: enough
    // runs that a byte of one would show on the count, few enough that the throws stay inside the fast
    // tier's second.
    private const int EventsOfAFailingTick = 8;
    private const int FailingWarmUpRuns = 50;
    private const int FailingRuns = 500;

    // A queue that is full whenever the host has submitted: every tick applies a tick's worth of commands
    // and the host submits as many for the last tick the queue reaches.
    private const int CommandsATick = 16;
    private const int TicksQueuedAhead = 4;
    private const int PlayerSlots = 4;

    /// <summary>
    /// A byte allocated here is a byte every tick of every world allocates: a collection during play, which
    /// is the hitch the performance rule forbids. The tick's own work is what is on the count - the log's
    /// tick and system, the zone each system opens, the two clock readings that time it and the metric
    /// sample that closes the tick - because the systems themselves do nothing.
    /// </summary>
    [Test]
    public void Advance_AfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64);
        var world = host.Build([new ScheduleLoadModule(Systems)]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every run advanced the world, and every tick ran every system, the engine's
        // command step among them.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(world.SystemCount, Is.EqualTo(Systems + 1));
        Assert.That(host.Profiler.ZonesClosed, Is.EqualTo((long)(WarmUpRuns + MeasuredRuns) * (Systems + 1)));
    }

    /// <summary>
    /// What a passing check costs a tick that checks every one of its rules: nothing. An invariant that finds
    /// nothing broken makes no call and composes no message, the context it is handed is a struct, and the
    /// list the check collects into is taken once when the world is built and cleared, never grown
    /// (work/m2-invariants-bundles/progress.md, T1).
    /// </summary>
    [Test]
    public void Advance_CheckingEveryRuleEveryTick_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64, checkInterval: 1);
        var witnesses = new SameTickWitness[Invariants];
        var world = host.Build([new ScheduleLoadModule(Systems), .. WitnessedBy(witnesses)]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick checked every rule, and every check found the rule kept. The
        // engine's command step is among the world's systems.
        Assert.That(world.InvariantCount, Is.EqualTo(Invariants));
        Assert.That(world.SystemCount, Is.EqualTo(Systems + Invariants + 1));
        Assert.That(witnesses[0].Checks, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(witnesses[^1].Checks, Is.EqualTo(WarmUpRuns + MeasuredRuns));
    }

    /// <summary>
    /// What a rule that reads the store it declared costs a tick: nothing. Granting the rule the stores it
    /// declared, asking the world's access check at every read it makes and taking the grants back again are
    /// all part of a checked tick.
    /// </summary>
    [Test]
    public void Advance_CheckingARuleThatReadsTheStoreItDeclared_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64);
        var module = new LedgerModule("a:mod", "a:ledger", ruleAccess: LedgerRuleAccess.ReadsWhatItDeclared);
        var world = host.Build([module]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick checked the rule, and the world was checking its store access too.
        Assert.That(module.Rule!.Checks, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(world.ChecksStoreAccess, Is.True);
    }

    /// <summary>
    /// Stores are registered, and checked for a shared ID, when the world is built; a tick only writes into
    /// the columns the world already owns. A byte here would mean a tick still paid for registration, or that
    /// reaching a registered store's column allocates. With the access check on and with it off: granting a
    /// system its declared stores, asking the check at each access and marking the declared writes are all
    /// part of the tick. So are hashing every written store when the tick closes and recording the hashes in
    /// the trail, which is full and dropping its oldest tick long before the measured ticks begin.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Advance_OfAWorldWithRegisteredStoresAfterWarmUp_AllocatesNothing(bool checksStoreAccess)
    {
        using var host = new WorldHost(
            timedTicks: 64, checksStoreAccess: checksStoreAccess, hashTicks: HashTicksKept);
        var bank = new LedgerModule("a:bank", "a:ledger", LedgerRows);
        var world = host.Build([bank, new LedgerModule("a:mint", "a:coins", LedgerRows)]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick's system wrote the world's own store.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(
            bank.Made[0].Read<long>(LedgerModule.TickColumn).ToArray(),
            Is.All.EqualTo((long)(WarmUpRuns + MeasuredRuns)));

        // Nor was the hashing: both stores were hashed at every tick, and the trail holds the last ticks'
        // entries for them and for the world's own store of its entity IDs.
        Assert.That(bank.Made[0].HashCount, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(world.HashTrail.Count, Is.EqualTo(HashTicksKept * 3));
        Assert.That(world.HashTrail[world.HashTrail.Count - 1].Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns - 1));
    }

    /// <summary>
    /// A system that splits its work is handed the scheduler, the chunk size and its chunks' streams in a
    /// context that is a plain value, and its job keeps a copy: a byte here would mean handing them over, or
    /// making a chunk's stream, allocates. The count is the calling thread's, which on one thread runs every
    /// chunk; what a worker allocates between chunks is the scheduler's own test (Economicon.Core.Tests,
    /// JobSchedulerAllocationTests).
    /// </summary>
    [TestCase(1)]
    [TestCase(8)]
    public void Advance_OfAWorldWhoseSystemsRunOnTheSchedulerAfterWarmUp_AllocatesNothing(int threads)
    {
        using var host = new WorldHost(hashTicks: HashTicksKept, threads: threads, chunkSize: 16);
        var world = host.Build([new FieldsModule(FieldRows)]);

        var allocated = Allocation.Measure(WarmUpRuns, FieldTicks, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: the last tick's fold of the levels is in the trail, and it is not the fold
        // of levels nobody wrote.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + FieldTicks));
        Assert.That(world.GetStore(FieldsModule.Total).HashCount, Is.EqualTo(WarmUpRuns + FieldTicks));
    }

    /// <summary>
    /// A host may ask for the world's state hash as often as every tick, to compare two runs as they go: it
    /// hashes the latest hash tick's store hashes where the trail keeps them and copies nothing.
    /// </summary>
    [Test]
    public void FinalStateHash_AfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(hashTicks: HashTicksKept);
        var world = host.Build(
            [new LedgerModule("a:bank", "a:ledger", LedgerRows), new LedgerModule("a:mint", "a:coins", LedgerRows)]);
        world.Advance();
        var asked = 0;
        ulong latest = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            latest = world.FinalStateHash();
            asked++;
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every run asked, and was given the hash of the one tick the world ran.
        Assert.That(asked, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(latest, Is.EqualTo(world.FinalStateHash()).And.Not.Zero);
    }

    /// <summary>
    /// Commands are queued and applied between and inside every tick of a session, so a byte here is a byte
    /// a tick: the queue's arrays are taken once from the capacities the world was built with. The queue is
    /// full after every round of submissions, in commands and in payload bytes, so every free slot is reused
    /// and the payload bytes are packed again and again; each tick's commands arrive in the reverse of the
    /// order they apply in, so every one is sorted into place. With the access check on and with it off.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void SubmitAndAdvance_WithTheCommandQueueFilledToCapacityAfterWarmUp_AllocateNothing(
        bool checksStoreAccess)
    {
        using var host = new WorldHost(
            timedTicks: 64,
            checksStoreAccess: checksStoreAccess,
            hashTicks: HashTicksKept,
            commands: CommandsATick * TicksQueuedAhead,
            commandPayloadBytes: CommandsATick * TicksQueuedAhead * Posting.ByteCount);
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        var post = new NamespacedId(PostingsModule.Post);
        var payload = Commands.PayloadOf(new Posting(Row: 0, Amount: 1), Posting.Write);
        SubmitATicksCommands(world, post, targetTick: 0, payload);
        SubmitATicksCommands(world, post, targetTick: 1, payload);
        SubmitATicksCommands(world, post, targetTick: 2, payload);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            SubmitATicksCommands(world, post, world.Tick + TicksQueuedAhead - 1, payload);
            world.Advance();
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick applied its commands, each posting the digit 1 to a row that keeps
        // its latest twelve, and the queue holds every tick but the one each run applied.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(postings.Values[0], Is.EqualTo(111_111_111_111));
        Assert.That(world.QueuedCommandCount, Is.EqualTo(CommandsATick * (TicksQueuedAhead - 1)));
    }

    /// <summary>
    /// A system that runs an action itself is on the tick path of every tick a mod's AI acts in, beside the
    /// commands that apply in the same tick: a byte here is a byte a tick. The verdict comes back by value,
    /// and the narrowing of the store check around the action touches only the stores the system and the
    /// action declared, so there is nothing to allocate with the check on either.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Advance_WithCommandsAppliedAndASystemRunningAnActionAfterWarmUp_AllocatesNothing(
        bool checksStoreAccess)
    {
        using var host = new WorldHost(
            timedTicks: 64,
            checksStoreAccess: checksStoreAccess,
            hashTicks: HashTicksKept,
            commands: CommandsATick * TicksQueuedAhead,
            commandPayloadBytes: CommandsATick * TicksQueuedAhead * Posting.ByteCount);

        // A row of its own, so what the system's call posts is not what the tick's commands post.
        var (world, caller) = Commands.CallingWorld(host, new Posting(Row: 1, Amount: 1));
        var post = new NamespacedId(PostingsModule.Post);
        var payload = Commands.PayloadOf(new Posting(Row: 0, Amount: 1), Posting.Write);
        SubmitATicksCommands(world, post, targetTick: 0, payload);
        SubmitATicksCommands(world, post, targetTick: 1, payload);
        SubmitATicksCommands(world, post, targetTick: 2, payload);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            SubmitATicksCommands(world, post, world.Tick + TicksQueuedAhead - 1, payload);
            world.Advance();
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick ran the system's call, which was accepted, and applied its commands.
        Assert.That(caller.Calls, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(caller.Verdict.IsAccepted, Is.True);
        Assert.That(world.QueuedCommandCount, Is.EqualTo(CommandsATick * (TicksQueuedAhead - 1)));
    }

    /// <summary>
    /// Rejections are on the same tick path as the commands that apply: a tick of a busy session rejects
    /// what a peer or a mod got wrong, and each rejection writes a log line and is counted on the world's
    /// metrics. A byte here is a byte a tick, so the reason's ID must be read at registration, the line
    /// written through the engine's own typed call and the counts recorded once a tick.
    /// </summary>
    [Test]
    public void Advance_WithEveryTicksCommandsRejectedAfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(
            timedTicks: 64,
            hashTicks: HashTicksKept,
            commands: CommandsATick * TicksQueuedAhead,
            commandPayloadBytes: CommandsATick * TicksQueuedAhead * Posting.ByteCount);
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        var post = new NamespacedId(PostingsModule.Post);

        // An amount of 0 is what the posting action refuses, so every command of every tick is rejected.
        var refused = Commands.PayloadOf(new Posting(Row: 0, Amount: 0), Posting.Write);
        SubmitATicksCommands(world, post, targetTick: 0, refused);
        SubmitATicksCommands(world, post, targetTick: 1, refused);
        SubmitATicksCommands(world, post, targetTick: 2, refused);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            SubmitATicksCommands(world, post, world.Tick + TicksQueuedAhead - 1, refused);
            world.Advance();
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick rejected every one of its commands, each leaving a line, and the
        // ledger the action would have written is untouched.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(postings.Values, Is.All.Zero);
        Assert.That(host.Log.LinesWritten, Is.EqualTo((long)(WarmUpRuns + MeasuredRuns) * CommandsATick));
        Assert.That(host.Log.LinesDropped, Is.Zero);
    }

    /// <summary>
    /// Publishing and reading sim events is on the tick path of every busy world: the load the engine is
    /// budgeted for is ten thousand of them a tick. A byte here is a byte a tick, so the buffer of a type
    /// must be taken once at the world's build, a read must be a span over it and the tick's total must be
    /// counted once, not once per event.
    /// </summary>
    [Test]
    public void Advance_PublishingAndReadingTenThousandEventsATickAfterWarmUp_AllocatesNothing()
    {
        // Fewer ticks than the other measurements take: at ten thousand events a tick the path runs twenty
        // million times here, which is what the count needs and what the fast tier's second allows.
        const int Ticks = 100;
        const int EventsATick = 10_000;
        using var host = new WorldHost(timedTicks: 64, hashTicks: HashTicksKept, eventCapacity: EventsATick);
        var seen = 0L;
        var signals = new SignalsModule("a:signals", posted =>
        [
            new SystemDeclaration(new NamespacedId("a:publish"), SystemPhase.Update,
                new ContextSystem((in SystemContext context) =>
                {
                    for (var each = 0; each < EventsATick; each++)
                    {
                        posted.Publish(in context, new Signal(each, each));
                    }
                })),
            new SystemDeclaration(new NamespacedId("a:read"), SystemPhase.Update,
                new ContextSystem((in SystemContext _) =>
                {
                    foreach (var signal in posted.PublishedThisTick)
                    {
                        seen += signal.Amount;
                    }
                }))
            {
                After = [new NamespacedId("a:publish")],
            },
        ]);
        var world = host.Build([signals]);

        var allocated = Allocation.Measure(Ticks, Ticks, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick published its ten thousand and the reader summed every one of
        // them, and the tick left the queue empty.
        Assert.That(world.Tick, Is.EqualTo(2 * Ticks));
        Assert.That(seen, Is.EqualTo(2L * Ticks * EventsATick * (EventsATick - 1) / 2));
        Assert.That(world.EventQueueIsEmpty, Is.True);
    }

    /// <summary>
    /// What a host does on every tick of a session: advance, then take the tick's outbound events, its
    /// module's own and the engine's rejections. A byte here is a byte a tick, so the host's buffer of a type
    /// must be taken once at the world's build and the handing-out must be the swap of two references.
    /// </summary>
    [Test]
    public void AdvanceAndReadTheOutboundEvents_WithEveryTicksCommandsRejectedAfterWarmUp_AllocateNothing()
    {
        const int SignalsATick = 8;

        // Fewer ticks than the other measurements take: each of these ticks rejects sixteen commands and
        // publishes twenty-four events, so a thousand of them run the path enough times to catch a byte and
        // stay well inside the fast tier's second (progress.md, T6).
        const int Ticks = 1_000;
        using var host = new WorldHost(
            timedTicks: 64,
            hashTicks: HashTicksKept,
            commands: CommandsATick * TicksQueuedAhead,
            commandPayloadBytes: CommandsATick * TicksQueuedAhead * Posting.ByteCount);
        var signals = new SignalsModule(
            "a:signals",
            posted =>
            [
                new SystemDeclaration(new NamespacedId("a:publish"), SystemPhase.Update,
                    new ContextSystem((in SystemContext context) =>
                    {
                        for (var each = 0; each < SignalsATick; each++)
                        {
                            posted.Publish(in context, new Signal(each, each));
                        }
                    })),
            ],
            outbound: true);
        WorldEvent<CommandRejected>? rejections = null;
        var world = host.Build(
        [
            new PostingsModule(),
            signals,
            new RegisteringModule(
                "b:rejections",
                builder => rejections = builder.GetEventType<CommandRejected>(
                    new NamespacedId(CommandRejections.EventType))),
        ]);
        var post = new NamespacedId(PostingsModule.Post);

        // An amount of 0 is what the posting action refuses, so every command of every tick is rejected.
        var refused = Commands.PayloadOf(new Posting(Row: 0, Amount: 0), Posting.Write);
        SubmitATicksCommands(world, post, targetTick: 0, refused);
        SubmitATicksCommands(world, post, targetTick: 1, refused);
        SubmitATicksCommands(world, post, targetTick: 2, refused);
        var read = 0L;

        var allocated = Allocation.Measure(WarmUpRuns, Ticks, _ =>
        {
            SubmitATicksCommands(world, post, world.Tick + TicksQueuedAhead - 1, refused);
            world.Advance();
            read += signals.Made!.OutboundLastTick.Length + rejections!.OutboundLastTick.Length;
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: the host took every tick's signals and every tick's rejections, and the tick
        // left the sim's own queue empty.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + Ticks));
        Assert.That(read, Is.EqualTo((long)(WarmUpRuns + Ticks) * (SignalsATick + CommandsATick)));
        Assert.That(world.EventQueueIsEmpty, Is.True);
    }

    // The tick's commands, last in apply order first.
    /// <summary>
    /// Setting a tunable is on the tick path of any world a player, a console or the control API is turning
    /// knobs on, and the value is found by the ID's 64-bit key in the payload: a byte here would mean the
    /// key is read through text, or the row looked up through a dictionary.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void AdvanceWithASetTunableCommandEveryTickAfterWarmUp_AllocatesNothing(bool submittedTyped)
    {
        using var host = new WorldHost(
            timedTicks: 64,
            hashTicks: HashTicksKept,
            commands: CommandsATick * TicksQueuedAhead,
            commandPayloadBytes: CommandsATick * TicksQueuedAhead * SetTunable.ByteCount);
        var module = new TunablesModule();
        var world = host.Build([module]);
        var type = new NamespacedId(Tunables.CommandType);
        var set = SetTunable.Of(new NamespacedId(TunablesModule.Rate), TunablesModule.HighestRate);
        var bytes = Commands.PayloadOf(set, SetTunable.Write);

        void SubmitATicksSets(long targetTick)
        {
            if (submittedTyped)
            {
                SubmitATicksSetsTyped(world, type, targetTick, in set);
            }
            else
            {
                SubmitATicksCommands(world, type, targetTick, bytes);
            }
        }

        SubmitATicksSets(0);
        SubmitATicksSets(1);
        SubmitATicksSets(2);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            SubmitATicksSets(world.Tick + TicksQueuedAhead - 1);
            world.Advance();
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every set applied, nothing was refused, and the tunable the ticks read is
        // the one the commands set.
        Assert.Multiple(() =>
        {
            Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
            Assert.That(module.RateOfTheWorld!.Value, Is.EqualTo(TunablesModule.HighestRate));
            Assert.That(host.Log.LinesWritten, Is.Zero);
        });
    }

    /// <summary>
    /// A typed submit is what a host, a console or a mod uses when it has the action's input in hand: it
    /// writes the payload through the input's generated writer into the world's one payload buffer, which is
    /// kept between submits, so a byte here is a byte every submitting tick of a session allocates.
    /// </summary>
    [Test]
    public void SubmitTypedAndAdvance_WithTheCommandQueueFilledToCapacityAfterWarmUp_AllocateNothing()
    {
        using var host = new WorldHost(
            timedTicks: 64,
            hashTicks: HashTicksKept,
            commands: CommandsATick * TicksQueuedAhead,
            commandPayloadBytes: CommandsATick * TicksQueuedAhead * Posting.ByteCount);
        var postings = new PostingsModule();
        var world = host.Build([postings]);
        var post = new NamespacedId(PostingsModule.Post);
        var posting = new Posting(Row: 0, Amount: 1);
        SubmitATicksPostings(world, post, targetTick: 0, in posting);
        SubmitATicksPostings(world, post, targetTick: 1, in posting);
        SubmitATicksPostings(world, post, targetTick: 2, in posting);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ =>
        {
            SubmitATicksPostings(world, post, world.Tick + TicksQueuedAhead - 1, in posting);
            world.Advance();
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick applied its commands, each posting the digit 1 to a row that keeps
        // its latest twelve, and the queue holds every tick but the one each run applied.
        Assert.Multiple(() =>
        {
            Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
            Assert.That(postings.Values[0], Is.EqualTo(111_111_111_111));
            Assert.That(world.QueuedCommandCount, Is.EqualTo(CommandsATick * (TicksQueuedAhead - 1)));
        });
    }

    /// <summary>
    /// Commands that name entities, on the tick path of every tick the players of a session act in: the ID
    /// comes out of the payload the host wrote, the engine asks the allocator whether it is alive, and the
    /// action it runs spawns and removes through the world's command buffer. One command of each tick names
    /// a cart that is gone, which is the rejection a peer's stale order leaves. A byte here is a byte a tick.
    /// </summary>
    [Test]
    public void Advance_WithCommandsThatNameSpawnAndRemoveEntitiesAfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(
            timedTicks: 64,
            hashTicks: HashTicksKept,
            commands: CartCommandsATick,
            commandPayloadBytes: CartCommandsATick * Carting.ByteCount);
        var carts = new CartsModule();
        var world = host.Build([carts]);
        Yard.Spawn(world, carts, [1, 2, 3, 4]);

        var allocated = Allocation.Measure(WarmUpRuns, CartTicks, _ =>
        {
            SubmitATicksCartings(world, carts);
            world.Advance();
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick ran, each left one rejection line, the yard kept its four carts
        // through a replacement in every tick, and nothing is left queued.
        Assert.Multiple(() =>
        {
            Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + CartTicks));
            Assert.That(host.Log.LinesWritten, Is.EqualTo((long)(WarmUpRuns + CartTicks)));
            Assert.That(host.Log.LinesDropped, Is.Zero);
            Assert.That(world.Entities.LiveCount, Is.EqualTo(CartsKept));
            Assert.That(world.QueuedCommandCount, Is.Zero);
        });
    }

    /// <summary>
    /// The reset that closes a tick which threw costs nothing: a world whose ticks sometimes fail must no
    /// more collect than one whose ticks all pass. The throw itself allocates, and no test can take that
    /// off a count, so what is measured is what the world does once the exception is on its way out: the
    /// count is read in the host's exception filter, which runs after the runtime has walked the stack and
    /// before any finally runs, and again where the host's catch begins, which is after every finally the
    /// tick left - the reset among them. That interval holds nothing of the throw, so it is held at exact
    /// zero, and nothing allocates in it for a collection to land in. (Subtracting two windows that both
    /// carried the throw's bytes, as this test once did, read 240 B whenever a gen0 collection landed in
    /// one of them.) The commands a failed tick applied leave the queue through the call every passing tick
    /// makes, measured in SubmitAndAdvance_WithTheCommandQueueFilledToCapacityAfterWarmUp_AllocateNothing.
    /// </summary>
    [Test]
    public void Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating()
    {
        using var host = new WorldHost(timedTicks: 64, eventCapacity: EventsOfAFailingTick);
        var world = host.Build([new SignalsModule("a:signals", posted =>
        [
            new SystemDeclaration(new NamespacedId("a:publish"), SystemPhase.Update,
                new ContextSystem((in SystemContext context) =>
                {
                    for (var each = 0; each < EventsOfAFailingTick; each++)
                    {
                        posted.Publish(in context, new Signal(each, each));
                    }

                    throw new InvalidOperationException(FailingPostingAction.Failure);
                })),
        ], outbound: true)]);
        var failures = new FailedTicks(world);

        var withTheThrow = Allocation.Measure(
            FailingWarmUpRuns, FailingRuns, number => failures.Fail(counted: number >= FailingWarmUpRuns));

        Assert.That(failures.BytesAfterTheThrow, Is.Zero);

        // Nothing was skipped: every run's tick threw with its events still queued, so each reset had them to
        // drop inside the counted interval; the world never closed a tick, and the last reset left the queue
        // empty. The throws themselves were on the thread's count, which says the count was read.
        Assert.Multiple(() =>
        {
            Assert.That(failures.ThrowsCounted, Is.EqualTo(FailingRuns));
            Assert.That(failures.ThrowsWithNoEventsQueued, Is.Zero);
            Assert.That(world.Tick, Is.Zero);
            Assert.That(world.EventQueueIsEmpty, Is.True);
            Assert.That(withTheThrow, Is.Not.Zero);
        });
    }

    /// <summary>
    /// The bug this catches: the fault costing a world something for the rest of its life - a tick that from
    /// then on checks, copies or rebuilds anything because the world has broken once, or a restore that
    /// leaves a buffer the next ticks have to make again - so a game that recovered from one broken tick
    /// collects garbage every tick afterwards and stutters where it never did before.
    /// </summary>
    [TestCase(1)]
    [TestCase(8)]
    public void Advance_OfAWorldFaultedOnceAndRestoredAfterWarmUp_AllocatesNothing(int threads)
    {
        using var host = new WorldHost(hashTicks: HashTicksKept, threads: threads, chunkSize: 16);
        var world = host.Build([new FieldsModule(FieldRows), BreaksOnItsFirstAttempt()]);
        var beforeTheThrow = SavedWorldState.Of(world);
        Assert.Throws<InvalidOperationException>(world.Advance);
        Assert.That(world.Fault, Is.Not.Null, "the failed tick faults the world");
        world.Restore(beforeTheThrow);

        var allocated = Allocation.Measure(WarmUpRuns, FieldTicks, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: the world really was restored off its fault and ran every tick, folding the
        // levels into the trail at each of them.
        Assert.Multiple(() =>
        {
            Assert.That(world.Fault, Is.Null);
            Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + FieldTicks));
            Assert.That(world.GetStore(FieldsModule.Total).HashCount, Is.EqualTo(WarmUpRuns + FieldTicks));
        });
    }

    // A system that throws the first time it runs the world's first tick and never again: the tick the
    // restore puts the world back on runs through, so the ticks measured above are ordinary ones.
    private static SystemsModule BreaksOnItsFirstAttempt()
    {
        var threw = false;
        return new SystemsModule(
            "a:breaks",
            [
                new SystemDeclaration(new NamespacedId("a:breaks-once"), SystemPhase.Update,
                    new ContextSystem((in SystemContext context) =>
                    {
                        if (context.Tick == 0 && !threw)
                        {
                            threw = true;
                            throw new InvalidOperationException("This system cannot do its work.");
                        }
                    })),
            ]);
    }


    // The commands of one tick: the first cart is loaded and then replaced, and a cart that is gone is named
    // by a third, which the engine rejects. Submitted for the tick about to run, as a session's own commands
    // are once their target tick has come.
    private static void SubmitATicksCartings(World world, CartsModule carts)
    {
        var first = Yard.FirstCart(carts);
        Yard.Submit(world, Yard.LoadType, world.Tick, slot: 0, sequence: 0, first, tons: 1);
        Yard.Submit(world, Yard.ReplaceType, world.Tick, slot: 0, sequence: 1, first, tons: 2);
        Yard.Submit(world, Yard.LoadType, world.Tick, slot: 1, sequence: 0, Yard.NeverSpawned, tons: 1);
    }

    private static void SubmitATicksCommands(World world, NamespacedId type, long targetTick, byte[] payload)
    {
        for (var sequence = CommandsATick - 1; sequence >= 0; sequence--)
        {
            world.Submit(new Command(type, sequence % PlayerSlots, targetTick, sequence, payload));
        }
    }

    private static void SubmitATicksPostings(World world, NamespacedId type, long targetTick, in Posting posting)
    {
        for (var sequence = CommandsATick - 1; sequence >= 0; sequence--)
        {
            world.Submit(type, sequence % PlayerSlots, targetTick, sequence, in posting, Posting.Write);
        }
    }

    // Ticks of a world whose system throws, caught where a host would catch them, with the thread's byte count
    // read on either side of the unwinding. The exception is the tick's own and says nothing about the reset.
    private sealed class FailedTicks(World world)
    {
        // A failed tick faults the world and every later call is refused, so each run puts the world back
        // where the tick began: the restore is outside the counted interval, which starts at the throw.
        private readonly SavedWorldState _beforeTheThrow = SavedWorldState.Of(world);

        private long _atTheThrow;

        public long BytesAfterTheThrow { get; private set; }

        public int ThrowsCounted { get; private set; }

        public int ThrowsWithNoEventsQueued { get; private set; }

        public void Fail(bool counted)
        {
            try
            {
                world.Advance();
            }
            catch (InvalidOperationException) when (Thrown())
            {
                if (counted)
                {
                    BytesAfterTheThrow += GC.GetAllocatedBytesForCurrentThread() - _atTheThrow;
                    ThrowsCounted++;
                }
            }

            world.Restore(_beforeTheThrow);
        }

        // The filter runs in the runtime's first pass, which has built the exception's stack trace and run no
        // finally yet: the tick's events are still queued, and nothing the reset does is on the count.
        private bool Thrown()
        {
            if (world.EventQueueIsEmpty)
            {
                ThrowsWithNoEventsQueued++;
            }

            _atTheThrow = GC.GetAllocatedBytesForCurrentThread();
            return true;
        }
    }

    private static void SubmitATicksSetsTyped(
        World world, NamespacedId type, long targetTick, in SetTunable set)
    {
        for (var sequence = CommandsATick - 1; sequence >= 0; sequence--)
        {
            world.Submit(type, sequence % PlayerSlots, targetTick, sequence, in set, SetTunable.Write);
        }
    }

    // Ten rules, each kept by a witness that is also a system of the tick: the system writes the tick and the
    // check reads it back, so each check really reads state and finds the rule kept.
    private static IReadOnlyList<IModule> WitnessedBy(SameTickWitness[] witnesses)
    {
        var systems = new SystemDeclaration[witnesses.Length];
        var invariants = new InvariantDeclaration[witnesses.Length];
        for (var i = 0; i < witnesses.Length; i++)
        {
            witnesses[i] = new SameTickWitness();
            var name = FormattableString.Invariant($"engine:rule{i}");
            systems[i] = new SystemDeclaration(new(name), SystemPhase.Update, witnesses[i]);
            invariants[i] = InvariantsModule.Invariant(name, witnesses[i]);
        }

        return [new SystemsModule("a:writes", systems), new InvariantsModule("b:rules", invariants)];
    }
}