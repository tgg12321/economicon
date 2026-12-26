// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The engine's own benchmark suite: what `econ bench engine` holds and what one pass of it really runs.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class EngineSuiteTests
{
    private const string DiagLoad = "engine:diag-load";
    private const string FixedMath = "engine:fixed-math";
    private const string DMath = "engine:dmath";
    private const string DecimalMathDouble = "engine:decimal-math-double";
    private const string DecimalMathFloat = "engine:decimal-math-float";
    private const string RngDraws = "engine:rng-draws";
    private const string EntityIds = "engine:entity-ids";
    private const string PackOrder = "engine:pack-order";
    private const string EntityLoad = "engine:entity-load";

    // pack-order's definition: 200 folder packs with three dependencies each, read and ordered a tick. An odd
    // count of measured ticks puts the median on the middle tick, and 21 of a tick that costs a tenth of a
    // second are two seconds of a pass where 101 would be ten (questions.md, A38).
    private const int PackOrderWarmUpTicks = 5;
    private const int PackOrderMeasuredTicks = 21;

    // The budget T10 measured on the owner's PC, in milliseconds (progress.md, T10).
    private const double PackOrderMedianBudgetMilliseconds = 50;
    private const double PackOrderPercentile99BudgetMilliseconds = 150;
    private const double PackOrderMaximumBudgetMilliseconds = 150;

    private const string ScheduleLoad = "engine:schedule-load";
    private const string HashLoadScenario = "engine:hash-load";
    private const string JobsLoadOnOneThread = "engine:jobs-load-1-thread";
    private const string JobsLoadOnEightThreads = "engine:jobs-load-8-threads";
    private const string FieldImage = "engine:field-image";
    private const string SoundFrame = "engine:sound-frame";
    private const string SerializeLoad = "engine:serialize-load";
    private const string RulesLoadName = "engine:rules-load";
    private const string ModifierLoadName = "engine:modifier-load";
    private const string ContentRead = "engine:content-read";
    private const string DefsLookup = "engine:defs-lookup";
    private const string ContentLoadName = "engine:content-load";
    private const string PatchedContentLoadName = "engine:patched-content-load";
    private const string LiveQuery = "engine:live-query";
    private const string SnapshotQuery = "engine:snapshot-query";
    private const string SaveLoad = "engine:save-load";

    // content-load's definition: content-read's own pack read, bound, its references resolved and its
    // database built a tick - the whole load a game runs. content-read's tick counts, for content-read's
    // reasons: this tick is that tick with two more stages in it.
    private const int ContentLoadWarmUpTicks = 5;
    private const int ContentLoadMeasuredTicks = 11;

    // The goal's provisional median and the tail T5 set from its measurements, in milliseconds
    // (work/m3-defs-database/goal.md, *Performance*; progress.md, T5).
    private const double ContentLoadMedianBudgetMilliseconds = 400;
    private const double ContentLoadPercentile99BudgetMilliseconds = 900;
    private const double ContentLoadMaximumBudgetMilliseconds = 900;

    // patched-content-load's definition: content-read's pack with a mod over it - 2,000 patches, 1,000
    // replaces, 500 removes and 5,000 defs of the mod's own inheriting three levels deep - read, changed,
    // inherited, resolved and its database built a tick. content-load's tick counts, for content-load's
    // reasons: this tick is that tick with more in it.
    private const int PatchedContentLoadWarmUpTicks = 5;
    private const int PatchedContentLoadMeasuredTicks = 11;

    // The goal's median and the tail T9 set in proportion to content-load's, in milliseconds
    // (work/m3-inheritance-patching/goal.md, *Performance*; progress.md, T9).
    private const double PatchedContentLoadMedianBudgetMilliseconds = 600;
    private const double PatchedContentLoadPercentile99BudgetMilliseconds = 1_350;
    private const double PatchedContentLoadMaximumBudgetMilliseconds = 1_350;

    private const string ContentFingerprintName = "engine:content-fingerprint";

    // content-fingerprint's definition: the content patched-content-load builds - content-read's 20,000 defs
    // with the mod's 8,500 changes over them - fingerprinted a tick, the way a save, a replay or a joining
    // client asks for one. Reading and loading both packs happen in the scenario's start, which is not timed.
    // The patched load's tick counts, for its reasons: the same content, and an odd count of measured ticks
    // puts the median on the middle tick.
    private const int ContentFingerprintWarmUpTicks = 5;
    private const int ContentFingerprintMeasuredTicks = 11;

    // The median the owner set from T6's measurement and the tail T7 set in proportion to content-load's, in
    // milliseconds (goal.md, *Performance*; progress.md, T7).
    private const double ContentFingerprintMedianBudgetMilliseconds = 70;
    private const double ContentFingerprintPercentile99BudgetMilliseconds = 157.5;
    private const double ContentFingerprintMaximumBudgetMilliseconds = 157.5;

    // defs-lookup's definition: a million reads of a def field by its slot a tick, out of the database
    // content-read's 20,000 defs leave behind. The tick counts are fixed-math's and for its reasons: a tick
    // is milliseconds rather than microseconds, an odd count of measured ticks puts the median on the middle
    // tick, and 101 is the first odd count whose 99th percentile is not the slowest tick.
    private const int DefsLookupWarmUpTicks = 5;
    private const int DefsLookupMeasuredTicks = 101;

    // The goal's provisional median and the 99th percentile and slowest tick T4 set from its measurements, in
    // milliseconds (work/m3-defs-database/goal.md, *Performance*; progress.md, T4).
    private const double DefsLookupMedianBudgetMilliseconds = 2;
    private const double DefsLookupPercentile99BudgetMilliseconds = 4.9;
    private const double DefsLookupMaximumBudgetMilliseconds = 6.9;

    // content-read's definition: 20,000 defs of four types in one pack, 10 fields and 2 references each,
    // read, bound and validated a tick. An odd count of measured ticks puts the median on the middle tick,
    // and eleven of the most expensive tick in the suite keep one pass to 4.5 s: 26 ticks of it took a pass
    // on a hosted macOS runner past the two minutes a pass was allowed (progress.md, T9).
    private const int ContentReadWarmUpTicks = 5;
    private const int ContentReadMeasuredTicks = 11;

    // The budget T9 measured on the owner's PC, in milliseconds (progress.md, T9).
    private const double ContentReadMedianBudgetMilliseconds = 300;
    private const double ContentReadPercentile99BudgetMilliseconds = 900;
    private const double ContentReadMaximumBudgetMilliseconds = 900;

    // The scenarios of the engine's rendering suite, which is a suite of its own: they draw, where every
    // scenario above is a tick of the simulation on the processor alone (questions.md, A5).
    private const string SpritesLoad = EngineSuite.SpritesLoadName;
    private const string ArtLoad = EngineSuite.ArtLoadName;

    private const string CoreLoad = "engine:core-load";
    private const string CommandLoad = EngineSuite.CommandLoadName;
    private const string AutosaveLoad = EngineSuite.AutosaveLoadName;
    private const string CoreLoadInSession = EngineSuite.CoreLoadInSessionName;

    // The report's names for what the pass of core-load-in-session really did (progress.md, T6).
    private const string TurnsGathered = "turnsGathered";
    private const string CommandsRecorded = "commandsRecorded";

    // What the session may add to core-load's median, from goal.md's *Performance*: 50 us in the same run.
    private static readonly TimeSpan TheSessionMayAdd = TimeSpan.FromMicroseconds(50);

    private const string CoreLoadDebugRun = EngineSuite.CoreLoadDebugRunName;
    private const string CoreLoadInvariants = EngineSuite.CoreLoadInvariantsName;
    private const string CoreLoadInvariantsOff = EngineSuite.CoreLoadInvariantsOffName;

    // The report's names for what a rule-checking variant's world really held (progress.md, T6).
    private const string InvariantCount = "invariants";
    private const string CheckIntervalCount = "checkInterval";

    // The report's names for what the measured ticks of command-load really did (progress.md, T10).
    private const string CommandsApplied = "commandsApplied";
    private const string CommandsRejected = "commandsRejected";
    private const string SimEventsPublished = "simEventsPublished";
    private const string SimEventsRead = "simEventsRead";

    // The clients connected during a pass of core-load-served: none, which is what that scenario measures.
    private const string ClientsConnected = "clientsConnected";

    private const string CoreLoadRunReport = EngineSuite.CoreLoadRunReportName;
    private const string CoreLoadServed = EngineSuite.CoreLoadServedName;
    private const string CoreLoadReplay = EngineSuite.CoreLoadReplayName;
    private const string SweepLoadSolo = EngineSuite.SweepLoadSoloName;
    private const string SweepLoad = EngineSuite.SweepLoadName;

    // The sweep pair's definition: 32 core-load worlds a pass, and the sweep's median world at most a tenth
    // over the same world run alone (goal.md, *Performance*).
    private const int SweptWorlds = 32;
    private const int ATenthOver = 110;
    private const string WithNoDiagnostics = EngineSuite.CoreLoadWorldsWithNoDiagnostics;
    private const string WithCaptureOff = EngineSuite.CoreLoadWorldsWithCaptureOff;
    private const string WithCaptureOn = EngineSuite.CoreLoadWorldsWithCaptureOn;
    private const string FromContent = EngineSuite.CoreLoadWorldsFromContent;
    private const string FourWorldsAlone = EngineSuite.CoreLoadFourWorldsName;
    private const string FourPeers = EngineSuite.PeersLoadName;

    // The scenarios of the suite whose tick advances one world, in the order one pass runs them: every one
    // of them reports the order its systems ran in, their times and its state, and no other scenario does.
    // The sweep pair is not among them: a measured tick of either runs a world of its own from end to end,
    // so no one world's systems or state is the pass's, and what they report instead is every world's trail
    // (EngineSuite.SweepLoad.cs).
    private static readonly string[] WorldScenarios =
    [
        DiagLoad, ScheduleLoad, EntityLoad, CoreLoad, CommandLoad, EngineSuite.ReloadUnderLoadName,
        CoreLoadInSession, CoreLoadRunReport,
        CoreLoadServed, CoreLoadReplay, WithNoDiagnostics,
        WithCaptureOff, WithCaptureOn, FromContent, FourWorldsAlone, FourPeers, EngineSuite.PublishLoadNoViewName,
        EngineSuite.PublishLoadName, AutosaveLoad, EngineSuite.WatchLoadNoWatchName, EngineSuite.WatchLoadName,
        CoreLoadDebugRun, CoreLoadInvariants, CoreLoadInvariantsOff,
    ];

    // diag-load's M0 definition and the owner's budget for it (work/m0-diagnostics/goal.md; goal.md,
    // *Performance*).
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 10_000;

    // fixed-math's definition and the budget T6 measured (work/m1-fixed-math/goal.md, *Performance*;
    // progress.md, T6).
    private const int FixedMathWarmUpTicks = 5;
    private const int FixedMathMeasuredTicks = 101;

    // dmath's definition and the budget T15 settled (goal.md, *Performance*; progress.md, T15).
    private const int DMathWarmUpTicks = 5;
    private const int DMathMeasuredTicks = 101;

    // decimal-math-double's and decimal-math-float's definition (work/m2-decimal-math/goal.md,
    // *Performance*; progress.md, T9). The tick counts are dmath's and for its reasons.
    private const int FMathWarmUpTicks = 5;
    private const int FMathMeasuredTicks = 101;

    // rng-draws' definition. The tick counts are fixed-math's and for its reasons: an odd count of measured
    // ticks puts the median on the middle tick, 101 is the first odd count whose 99th percentile is not the
    // slowest tick, and five warm-up ticks fill caches where there is no compilation tier to climb out of.
    private const int RngDrawsWarmUpTicks = 5;
    private const int RngDrawsMeasuredTicks = 101;

    // entity-ids' definition. Its tick is microseconds rather than milliseconds, so the tick counts are
    // diag-load's order of magnitude and not fixed-math's: thousands of samples steady a median the clock
    // can barely resolve one tick of. An odd measured count puts the median on the middle tick.
    private const int EntityIdsWarmUpTicks = 100;
    private const int EntityIdsMeasuredTicks = 10_001;

    // schedule-load's definition (goal.md, *Performance*). Its tick is tens of microseconds, so the tick
    // counts are diag-load's and entity-ids' order of magnitude; an odd measured count puts the median on the
    // middle tick.
    private const int ScheduleLoadWarmUpTicks = 100;
    private const int ScheduleLoadMeasuredTicks = 10_001;

    // serialize-load's definition. Its tick is microseconds, as entity-ids' is, so it has that scenario's
    // tick counts and for its reasons.
    private const int SerializeLoadWarmUpTicks = 100;
    private const int SerializeLoadMeasuredTicks = 10_001;

    // Recorded from a run of the passes below; see the comments there.
    private const long SumOfAPassOfFixedMath = 824_874_976_176_532;

    // That sum as a person reads it, the decimal text Fixed64.ToString() gives: what the report carries for
    // the scenario (goal.md, *Done when*, "Visible").
    private const string SumOfAPassOfFixedMathAsText = "192056.1716371523";
    private const long SumOfAPassOfDMath = 4_733_891_927_061_620_362;

    // The eleven double functions and the seven float ones in the order a tick calls them, each the ID the
    // report carries for it (FMathDoubleLoad, FMathFloatLoad).
    private static readonly string[] TheElevenDoubleFunctions =
    [
        "engine:exp", "engine:log", "engine:log10", "engine:pow", "engine:sin", "engine:cos", "engine:tan",
        "engine:sincos", "engine:asin", "engine:acos", "engine:atan2",
    ];

    private static readonly string[] TheSevenFloatFunctions =
    [
        "engine:exp", "engine:log", "engine:log10", "engine:pow", "engine:sin", "engine:cos", "engine:acos",
    ];

    // What the pair of readings around one function reads as on the fake clock, whose every reading is a
    // microsecond later than the one before it.
    private const long AMicrosecondInNanoseconds = 1_000;

    // The folds of the 106 ticks each pass runs, recorded from a run and the same on every machine: the
    // arguments are drawn through these functions themselves and every result's bits are folded in.
    private const long SumOfAPassOfTheDoubleFunctions = 6_313_707_548_246_954_332;
    private const string FoldOfAPassOfTheDoubleFunctions = "0x579ECB904CF6515C";
    private const long SumOfAPassOfTheFloatFunctions = 5_479_343_215_596_302;
    private const string FoldOfAPassOfTheFloatFunctions = "0x0013776F01F7D30E";
    private const ulong SumOfAPassOfRngDraws = 15_125_691_344_883_854_961;

    // That sum as the report carries it: the 16 hex digits this goal writes a fold of random bits in.
    private const string SumOfAPassOfRngDrawsAsText = "0xD1E940238A00AE71";

    // The sum of the IDs a pass of entity-ids allocates, computed by the reference written from T10's layout
    // and reuse order rather than read off the loop (tmp/t15/reference.py; progress.md, T15).
    private const ulong SumOfAPassOfEntityIds = 4_468_935_451_369_270_500;
    private const string SumOfAPassOfEntityIdsAsText = "0x3E04D91D9703ECE4";

    // hash-load's definition (work/m1-table-stores-hashing/goal.md, *Performance*). The tick counts are
    // fixed-math's and for its reasons: a tick is milliseconds, an odd count of measured ticks puts the
    // median on the middle tick, and 101 is the first odd count whose 99th percentile is not the slowest tick.
    private const int HashLoadWarmUpTicks = 5;
    private const int HashLoadMeasuredTicks = 101;

    // The hash of the written table store a pass's last tick, number 105, leaves: computed by the scratch
    // program that lays the table's byte form out itself, every value as eight little-endian bytes
    // (tmp/t4/Reference; progress.md, T4), and the same on every machine.
    private const ulong HashAfterAPassOfHashLoad = 0xDB34E59C3CEE6BE5;
    private const string HashAfterAPassOfHashLoadAsText = "0xDB34E59C3CEE6BE5";

    // The report's name for how many times a pass's ticks hashed the store no tick writes (progress.md, T4).
    private const string UnwrittenStoreHashCount = "unwrittenStoreHashCount";
    // jobs-load's definition: one ordered reduction over a million elements a tick, in chunks of 1,024, on
    // 1 thread and on 8 (work/m1-jobs/goal.md, *Performance*; questions.md, A9). The tick counts are the
    // same for both, since the two medians are read against each other.
    private const int JobsLoadWarmUpTicks = 10;
    private const int JobsLoadMeasuredTicks = 101;
    private const int JobsLoadChunkSize = 1_024;
    private const int JobsLoadChunkCount = 977;

    // What a pass of jobs-load folds, whichever thread count it ran on: computed by a fold one thread makes
    // by hand with no scheduler, over the pass's 111 ticks, rather than read off the load (tmp/t4/fold,
    // work/m1-jobs/progress.md, T4).
    private const string SumOfAPassOfJobsLoadAsText = "0x030B47FBA13AE3FB";

    // entity-load's definition (goal.md, *Performance*). A tick is hundreds of microseconds, so the warm-up
    // is the 300 ticks the layout spike used - three turnovers of the thousand a tick churns, which is where
    // the free list and the tables reach the shape a long run holds them in - and the measured ticks are a
    // thousand, as the spike measured. An odd count puts the median on the middle tick.
    private const int EntityLoadWarmUpTicks = 300;
    private const int EntityLoadMeasuredTicks = 1_001;

    // The report's name for the entities the pass left alive (progress.md, T9).
    private const string LiveEntityCount = "liveEntityCount";

    // The report's names for what a pass of core-load-run-report did beside its times.
    private const string TicksRecorded = "ticksRecorded";
    private const string BytesBuffered = "bytesBuffered";

    // The report's names for what a pass of core-load-replay did beside its times: the ticks it played back
    // out of the recording, the checkpoints it held them against, and - reported beside the ticks because
    // they are the playback's setup and not in its measured time - the bytes of the recording it read and
    // the nanoseconds reading it and building its world took (goal.md, *Performance*, "How it is measured").
    private const string TicksPlayed = "ticksPlayed";
    private const string CheckpointsCompared = "checkpointsCompared";
    private const string ReplayBytes = "replayBytes";
    private const string ReplayReadNanoseconds = "replayReadNanoseconds";
    private const string WorldBuiltNanoseconds = "worldBuiltNanoseconds";

    // The ticks a core-load world takes to fill to 100,000 entities. They are the world's setup in the
    // recording, so the playback replays them in its setup too, and only the recording's own warm-up and
    // measured ticks are the ones a pass of the pair times.
    private static readonly int CoreLoadFillTicks = new CoreLoadModule().FillTicks;

    // Enough for the one entry that reaches the report writer's flush bound of 4,096 bytes, which is the
    // bound the hitch writer holds itself to as well (HitchCaptureTests).
    private const long FlushBoundAndOneEntry = 8 * 1024;

    // core-load's definition at the size the epic names (goal.md, *Performance*): 100,000 entities in four
    // archetypes, 1,000 removed and 1,000 spawned a tick, a field store of 65,536 rows, hash interval 1, on
    // eight worker threads. Its churn ratio is entity-load's, so its warm-up is that scenario's 300 ticks -
    // three turnovers of the thousand a tick churns, where the free list and the tables reach the shape a
    // long run holds them in - and the goal asks for at least a thousand measured ticks; an odd count puts
    // the median on the middle tick rather than the lower of two.
    private const int CoreLoadWarmUpTicks = 300;
    private const int CoreLoadMeasuredTicks = 1_001;
    private const int CoreLoadThreads = 8;
    private const int CoreLoadChunkSize = 1_024;

    // The chunks one tick cuts its work into at that size: each of the ten visit systems splits the 100,000
    // entities into 98 chunks of 1,024 and the fold splits the 65,536-row field store into 64.
    private const int CoreLoadChunkCount = (10 * 98) + (2 * 64);

    // rules-load's definition (work/m3-rules-compile/goal.md, *Performance*). The tick counts are fixed-math's
    // and for its reasons: a tick is milliseconds, an odd count of measured ticks puts the median on the
    // middle tick, and 101 is the first odd count whose 99th percentile is not the slowest tick.
    private const int RulesLoadWarmUpTicks = 5;
    private const int RulesLoadMeasuredTicks = 101;

    // The fold of a pass of rules-load. It was not read off the scenario: the speed trial that chose the
    // compiled form reached it with three hand-built evaluators and with the two rules written by hand in C#,
    // before the compiler existed (work/m3-rules-compile/progress.md, T2, "100,000 rows: 21FE8D3646E90A14").
    private const ulong FoldOfAPassOfRulesLoad = 0x21FE_8D36_46E9_0A14;
    private const string FoldOfAPassOfRulesLoadAsText = "0x21FE8D3646E90A14";

    // modifier-load's definition (goal.md, *Performance*). The tick counts are rules-load's and for its
    // reasons: the tick is of the same order and kind.
    private const int ModifierLoadWarmUpTicks = 5;
    private const int ModifierLoadMeasuredTicks = 101;

    // The fold of a pass of modifier-load. It was not read off the scenario: the eight modifiers were written
    // out a second time, over the published steps of SplitMix64 and of Fixed64's round-to-even multiply, and
    // the fold of 100,000 rows over 106 ticks computed from that (progress.md, T3). The same arithmetic at a
    // thousand rows is what ModifierLoadTests pins the tick against, written a third time in C#.
    private const ulong FoldOfAPassOfModifierLoad = 0x17D6_B936_204C_1E80;
    private const string FoldOfAPassOfModifierLoadAsText = "0x17D6B936204C1E80";

    [Test]
    public void Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(
            scenarios.Select(scenario => scenario.Name),
            Is.EqualTo(new[]
            {
                DiagLoad, FixedMath, DMath, DecimalMathDouble, DecimalMathFloat, RngDraws, EntityIds,
                ScheduleLoad, HashLoadScenario, FieldImage,
                SerializeLoad, PackOrder, EntityLoad, ContentRead, RulesLoadName, ModifierLoadName, DefsLookup,
                ContentLoadName,
                PatchedContentLoadName, ContentFingerprintName, JobsLoadOnOneThread, JobsLoadOnEightThreads, CoreLoad, CommandLoad,
                EngineSuite.ReloadUnderLoadName, CoreLoadInSession,
                CoreLoadRunReport, CoreLoadServed, CoreLoadReplay, WithNoDiagnostics, WithCaptureOff,
                WithCaptureOn, FromContent, FourWorldsAlone, FourPeers, SweepLoadSolo, SweepLoad,
                EngineSuite.PublishLoadNoViewName, EngineSuite.PublishLoadName, AutosaveLoad,
                LiveQuery, SnapshotQuery,
                EngineSuite.WatchLoadNoWatchName, EngineSuite.WatchLoadName, SaveLoad,
                EngineSuite.SaveRemapName, SpritesLoad, ArtLoad,
                CoreLoadDebugRun, CoreLoadInvariants, CoreLoadInvariantsOff,
                EngineSuite.TableLoadName, SoundFrame, EngineSuite.ScreenOpenName,
                EngineSuite.SnapshotDiffName,
            }));
        Assert.That(Named(scenarios, DiagLoad).WarmUpTicks, Is.EqualTo(WarmUpTicks));
        Assert.That(Named(scenarios, DiagLoad).MeasuredTicks, Is.EqualTo(MeasuredTicks));

        // The budget travels with the scenario, so the verb holds none of its own: goal.md, *Moddability*
        // ("Budgets are handed in by whoever adds the scenario, not fixed inside the verb").
        Assert.That(Named(scenarios, DiagLoad).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(200),
            Percentile99: TimeSpan.FromMicroseconds(400),
            Maximum: TimeSpan.FromMilliseconds(2))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldFixedMathAtAMillionProductsATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, FixedMath).WarmUpTicks, Is.EqualTo(FixedMathWarmUpTicks));
        Assert.That(Named(scenarios, FixedMath).MeasuredTicks, Is.EqualTo(FixedMathMeasuredTicks));
        Assert.That(FixedMathLoad.ProductsPerTick, Is.EqualTo(1_000_000));

        // Tightened from the goal's provisional median of 6.9 ms to what the owner's PC measured; the slowest
        // tick keeps the whole frame. A budget may be tightened and never loosened (goal.md, *Performance*).
        Assert.That(Named(scenarios, FixedMath).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(2.5),
            Percentile99: TimeSpan.FromMilliseconds(3.5),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldDMathAtTwentyFiveThousandCallsOfEachAndTheFramesBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, DMath).WarmUpTicks, Is.EqualTo(DMathWarmUpTicks));
        Assert.That(Named(scenarios, DMath).MeasuredTicks, Is.EqualTo(DMathMeasuredTicks));
        Assert.That(DMathLoad.CallsPerFunctionPerTick, Is.EqualTo(25_000));

        // The median stays at the goal's provisional frame, which the owner's PC came in 1.56x under: too
        // little room to tighten it on the machine he games on. The slowest tick may cost two frames, the
        // most any frame may during play. A budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T15).
        Assert.That(Named(scenarios, DMath).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(6.9),
            Percentile99: TimeSpan.FromMilliseconds(6.9),
            Maximum: TimeSpan.FromMilliseconds(13.8))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldTheDoubleFunctionsAtTenThousandCallsOfEachAndTheFramesBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, DecimalMathDouble).WarmUpTicks, Is.EqualTo(FMathWarmUpTicks));
        Assert.That(Named(scenarios, DecimalMathDouble).MeasuredTicks, Is.EqualTo(FMathMeasuredTicks));
        Assert.That(FMathDoubleLoad.CallsPerFunctionPerTick, Is.EqualTo(10_000));

        // The budget T9 measured on the owner's PC, tightened from the goal's provisional frame; the slowest
        // tick may cost two frames, the most any frame may during play. A budget may be tightened and never
        // loosened (work/m2-decimal-math/goal.md, *Performance*; progress.md, T9).
        Assert.That(Named(scenarios, DecimalMathDouble).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(6.9),
            Percentile99: TimeSpan.FromMilliseconds(6.9),
            Maximum: TimeSpan.FromMilliseconds(13.8))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldTheFloatFunctionsAtTenThousandCallsOfEachAndTheirBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, DecimalMathFloat).WarmUpTicks, Is.EqualTo(FMathWarmUpTicks));
        Assert.That(Named(scenarios, DecimalMathFloat).MeasuredTicks, Is.EqualTo(FMathMeasuredTicks));
        Assert.That(FMathFloatLoad.CallsPerFunctionPerTick, Is.EqualTo(10_000));

        Assert.That(Named(scenarios, DecimalMathFloat).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(4.4),
            Percentile99: TimeSpan.FromMilliseconds(4.4),
            Maximum: TimeSpan.FromMilliseconds(8.8))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldRngDrawsAtAMillionDrawsATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, RngDraws).WarmUpTicks, Is.EqualTo(RngDrawsWarmUpTicks));
        Assert.That(Named(scenarios, RngDraws).MeasuredTicks, Is.EqualTo(RngDrawsMeasuredTicks));
        Assert.That(RngDrawsLoad.EntitiesPerTick, Is.EqualTo(1_000_000));

        // Tightened from the goal's provisional median of 6.9 ms to 1.9x the slowest median of five Release
        // runs on the owner's PC, and the 99th percentile to 2.5x the worst, as fixed-math's budget is; the
        // slowest tick keeps the whole frame. A budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T14).
        Assert.That(Named(scenarios, RngDraws).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(4.6),
            Percentile99: TimeSpan.FromMilliseconds(6.3),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldScheduleLoadAtTwoHundredSystemsAndTheEpicsBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, ScheduleLoad).WarmUpTicks, Is.EqualTo(ScheduleLoadWarmUpTicks));
        Assert.That(Named(scenarios, ScheduleLoad).MeasuredTicks, Is.EqualTo(ScheduleLoadMeasuredTicks));
        Assert.That(ScheduleLoadModule.Systems, Is.EqualTo(200));

        // Tightened from the epic's provisional median of 50 us to 1.9x the slowest median of six Release
        // runs on the owner's PC, and the 99th percentile to 2.5x the worst, as the other scenarios' budgets
        // are. The slowest tick stays at the epic's 1 ms: at 11.5 us a tick the worst of ten thousand is the
        // operating system and not the work, and the maximum is also what counts a hitch. A budget may be
        // tightened and never loosened (goal.md, *Performance*; progress.md, T8).
        Assert.That(Named(scenarios, ScheduleLoad).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(22),
            Percentile99: TimeSpan.FromMicroseconds(35),
            Maximum: TimeSpan.FromMilliseconds(1))));
    }

    // The verb handed this scenario alone, as the tests above are: the ticks counted below are its own
    // 10,101. Slow: 10,101 ticks of two hundred systems are well past the fast tier in a Debug build.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfScheduleLoad_AndReportsEverySystemWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, ScheduleLoad, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), ScheduleLoad)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain(
                $"ok      {ScheduleLoad}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The world's zone around each of its systems, on every tick of the pass: the ticks really ran.
        Assert.That(engine.ScheduleLoadTicksRun, Is.EqualTo(ScheduleLoadWarmUpTicks + ScheduleLoadMeasuredTicks));

        // And the text report names its systems in one bounded line, however many of them there are: the
        // load's two hundred systems and the engine's command step, three of them named, and the line ends
        // there. On this clock every system took no time at all, so the three it names are the three lowest
        // IDs, the command step's first.
        Assert.That(
            output.ToString(),
            Does.Contain(
                "        systems 201, slowest by median: engine:apply-commands (ApplyCommands) 0 ns, "
                + "engine:system000 (ApplyCommands) 0 ns, engine:system001 (PreUpdate) 0 ns" + Environment.NewLine));

        // And says what the world's state came to: no module of it registered a store, so the one it has is
        // its own store of its entity IDs, which it never spawned into (work/m1-entities/progress.md, T6).
        Assert.That(
            output.ToString(),
            Does.Contain(
                FormattableString.Invariant(
                    $"        final state hash 0x{NoEntities.FinalStateHashOfAWorldWithNoOtherStore:X16}, stores 1")
                + Environment.NewLine));
        Assert.That(exitCode, Is.Zero);
    }

    // A budget is a promise about the tick players get, and that tick checks neither which stores a system
    // touches nor the world's own rules: the worlds the verb measures are built with the one switch of a
    // debug run off, where every test's world has it on (work/m1-table-stores-hashing/goal.md, *Done when*,
    // item 5; work/m2-invariants-bundles/goal.md, *Done when*, "On in debug runs"). A scenario that wants
    // its rules checked asks for a check interval of its own.
    [Test]
    public void Scenarios_ThatRunAWorld_BuildItToCheckNeitherStoreAccessNorItsRules()
    {
        using var engine = new EngineSuite();
        var scenarios = engine.Scenarios();
        var nothingStartedYet = (engine.DiagLoadChecksStoreAccess, engine.ScheduleLoadChecksStoreAccess);

        _ = Named(scenarios, DiagLoad).Start(new StandingClock());
        _ = Named(scenarios, ScheduleLoad).Start(new StandingClock());

        Assert.That(nothingStartedYet, Is.EqualTo(((bool?)null, (bool?)null)));
        Assert.That(engine.DiagLoadChecksStoreAccess, Is.False);
        Assert.That(engine.ScheduleLoadChecksStoreAccess, Is.False);
        Assert.That(engine.DiagLoadCheckInterval, Is.Zero);
        Assert.That(engine.ScheduleLoadCheckInterval, Is.Zero);
    }

    // The same promise about the other switch a debug run turns on: hashing every store every tick is work no
    // release tick does, so a world the verb measures must not do it either (work/m2-replays/goal.md, *Done
    // when*, item 1, and adversary round 1, finding 5).
    [Test]
    public void Scenarios_ThatRunAWorld_BuildItNotToHashEveryStoreEveryTick()
    {
        using var engine = new EngineSuite();
        var scenarios = engine.Scenarios();
        var nothingStartedYet =
            (engine.DiagLoadHashesEveryStoreEveryTick, engine.ScheduleLoadHashesEveryStoreEveryTick);

        _ = Named(scenarios, DiagLoad).Start(new StandingClock());
        _ = Named(scenarios, ScheduleLoad).Start(new StandingClock());

        Assert.That(nothingStartedYet, Is.EqualTo(((bool?)null, (bool?)null)));
        Assert.That(engine.DiagLoadHashesEveryStoreEveryTick, Is.False);
        Assert.That(engine.ScheduleLoadHashesEveryStoreEveryTick, Is.False);
    }
    // 10,100 ticks of the load are a second and more of a Debug build, well past the fast tier (plan, T14).
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        // A standing clock: every tick reads as no time at all, so nothing here is judged on the speed of the
        // machine the tests run on, and every scenario is held to a baseline of the same nothing. The names
        // come from the suite's own list and not from one written down here, so a scenario added to the suite
        // arrives with a baseline instead of failing this pass for want of one (progress.md, T10).
        using var engine = new EngineSuite();
        var baselines = BaselineFile.ReadFrom(path);
        foreach (var scenario in engine.Scenarios())
        {
            baselines.Record(
                TestBench.Machine, scenario.Name, new ScenarioBaseline(0, 0, 0),
                BenchCommand.BesideTheRestOfItsSuite);
        }

        // One picture of the scenario's own grid, so the pass's whole output can be checked below without a
        // size written down here: a picture's compressed length is not promised between .NET versions or
        // platforms, and this test runs on three (goal.md, *Done when*, "Same pixels on every machine").
        using var onePicture = new FieldImageLoad();
        onePicture.RunTick();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            engine.Scenarios());

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {DiagLoad}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The thousand zones of every tick, warm-up and measured: the pass ran the load and nothing else.
        Assert.That(engine.DiagLoadTicksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));

        // And the hundred lines of every tick: the load runs with its zones captured and below its log's
        // limit, so it does the work it did when its baseline was stored (work/m1-jobs/goal.md).
        Assert.That(engine.DiagLoadLinesWritten, Is.EqualTo((WarmUpTicks + MeasuredTicks) * 100));
        Assert.That(engine.DiagLoadLinesDropped, Is.Zero);
        // field-image is the one scenario of the suite that allocates, so its line says bytes of its own and
        // the run still passes: the exit code below is what proves the pass kept inside its allowance.
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {FieldImage}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, "));

        // One whole picture for each of its ticks, warm-up and measured, which no pass that skipped a tick or
        // ran one twice could reach.
        Assert.That(
            engine.FieldImageBytesWritten,
            Is.EqualTo((FieldImageWarmUpTicks + FieldImageMeasuredTicks) * onePicture.BytesWritten));
        Assert.That(output.ToString(), Does.Contain($"produced {engine.FieldImageBytesWritten} bytes"));

        // Every scenario of the suite but the rendering ones, which the verb left out of this pass: a pass of
        // the engine's own suite needs no GPU, and the scenes that do are reached only by asking for the
        // rendering suite (questions.md, A5). Were they in this pass, this test would draw a thousand frames
        // of 100,000 sprites on a machine the suite promises nothing of a GPU on.
        Assert.That(output.ToString(), Does.Not.Contain($"{EngineSuite.RenderSuiteName}:"));
        var ofTheEngineSuite = engine.Scenarios()
            .Count(scenario => scenario.Name.StartsWith($"{EngineSuite.Name}:", StringComparison.Ordinal));
        Assert.That(
            output.ToString(),
            Does.Contain($"{ofTheEngineSuite} scenarios: {ofTheEngineSuite} passed"));

        // The whole report as the message: a pass that failed on one machine and not another says which
        // scenario and which number it was, without another run to find out (progress.md, T11).
        Assert.That(exitCode, Is.Zero, output.ToString());
    }

    // The verb handed this scenario alone, so the sum checked below is of its own 106 ticks and says nothing
    // about whichever scenarios ran beside it; the whole suite's pass is the test above.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfFixedMath_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, FixedMath, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), FixedMath)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {FixedMath}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the 106 ticks the pass runs, recorded from a run and the same on every machine (Fixed64
        // is integer arithmetic throughout). A pass that skipped a tick, ran one twice or had part of a tick's
        // loop elided reaches another number.
        Assert.That(engine.FixedMathAccumulated.Raw, Is.EqualTo(SumOfAPassOfFixedMath));

        // And the report says so, in the decimal text the engine prints a Fixed64 in: a reader of the report
        // sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {SumOfAPassOfFixedMathAsText}"));
        Assert.That(exitCode, Is.Zero);
    }

    // The scenario's own line, without running a pass: the suite reports the sum as text, and before any
    // tick that sum is zero. The pass above is what proves the number itself.
    [Test]
    public void Scenarios_FixedMathBeforeAPass_ProducesTheSumSoFarAsDecimalText()
    {
        using var engine = new EngineSuite();

        var produced = Named(engine.Scenarios(), FixedMath).Produced?.Invoke();

        Assert.That(produced, Is.EqualTo("0.0000000000"));
    }

    // Nothing but fixed-math says what its pass produced: diag-load counts its ticks through its profiler and
    // dmath's sum is raw bits rather than a value anyone reads (progress.md, T16).
    [Test]
    public void Scenarios_TheOtherTwo_ProduceNothing()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, DiagLoad).Produced?.Invoke(), Is.Null);
        Assert.That(Named(scenarios, DMath).Produced?.Invoke(), Is.Null);
    }

    // The verb handed this scenario alone, as the tests above are: the sum checked below is of its own 106
    // ticks.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfRngDraws_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, RngDraws, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), RngDraws)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {RngDraws}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the 106 ticks the pass runs, recorded from a run and the same on every machine: a draw
        // is 64-bit integer arithmetic throughout, and the two tick sums the load's own tests pin come from a
        // reference written from the sources. A pass that skipped a tick, ran one twice or had part of a
        // tick's loop elided reaches another number.
        Assert.That(engine.RngDrawsAccumulated, Is.EqualTo(SumOfAPassOfRngDraws));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {SumOfAPassOfRngDrawsAsText}"));
        Assert.That(exitCode, Is.Zero);
    }

    // The verb handed this scenario alone, as the test above is: the sum checked below is of its own 106
    // ticks.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfDMath_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, DMath, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), DMath)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {DMath}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the 106 ticks the pass runs, recorded from a run and the same on every machine: Sqrt,
        // Exp, Log and Pow are integer arithmetic throughout. A pass that skipped a tick, ran one twice or
        // had part of a tick's loop elided reaches another number.
        Assert.That(engine.DMathAccumulated, Is.EqualTo(SumOfAPassOfDMath));
        Assert.That(exitCode, Is.Zero);
    }

    // The two passes below are handed their scenario alone, as the passes above are, and measured on the
    // fake clock rather than the standing one: every reading of it is a microsecond later, so the pair of
    // readings around each function reads as exactly 1,000 ns for it and the per-function times the JSON
    // carries are the same number on every machine (work/m2-decimal-math/goal.md, *Visibility*).
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsEveryTickOfTheDoubleFunctions_AndHoldsEachFunctionsOwnTime()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, DecimalMathDouble, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();

        var run = TestBench.Run(
            ["bench", "engine", "--json", "--baselines", path],
            _ => [Named(engine.Scenarios(), DecimalMathDouble)]);

        Assert.That(run.Error, Is.Empty);
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();
        var functions = scenario.GetProperty("systems").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                functions.Select(function => function.GetProperty("system").GetString()),
                Is.EqualTo(TheElevenDoubleFunctions));

            // Each function's own three numbers, beside the scenario's total: the width it was measured at
            // stands where a world's scenario names the phase its system ran in.
            Assert.That(functions.Select(function => function.GetProperty("phase").GetString()),
                Is.All.EqualTo("double"));
            Assert.That(
                functions.Select(function => function.GetProperty("medianNanoseconds").GetInt64()),
                Is.All.EqualTo(AMicrosecondInNanoseconds));
            Assert.That(
                functions.Select(function => function.GetProperty("percentile99Nanoseconds").GetInt64()),
                Is.All.EqualTo(AMicrosecondInNanoseconds));
            Assert.That(
                functions.Select(function => function.GetProperty("maximumNanoseconds").GetInt64()),
                Is.All.EqualTo(AMicrosecondInNanoseconds));

            // No byte over the 101 measured ticks, and the fold of every result's bits the pass produced:
            // a pass that skipped a tick, ran one twice or had part of a tick's loop elided reaches another
            // number. It is the same on every machine, which is what these functions are for.
            Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("produced").GetString(), Is.EqualTo(FoldOfAPassOfTheDoubleFunctions));
            Assert.That(engine.FMathDoubleAccumulated, Is.EqualTo(SumOfAPassOfTheDoubleFunctions));
        });
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsEveryTickOfTheFloatFunctions_AndHoldsEachFunctionsOwnTime()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, DecimalMathFloat, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();

        var run = TestBench.Run(
            ["bench", "engine", "--json", "--baselines", path],
            _ => [Named(engine.Scenarios(), DecimalMathFloat)]);

        Assert.That(run.Error, Is.Empty);
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();
        var functions = scenario.GetProperty("systems").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                functions.Select(function => function.GetProperty("system").GetString()),
                Is.EqualTo(TheSevenFloatFunctions));
            Assert.That(functions.Select(function => function.GetProperty("phase").GetString()),
                Is.All.EqualTo("float"));
            Assert.That(
                functions.Select(function => function.GetProperty("medianNanoseconds").GetInt64()),
                Is.All.EqualTo(AMicrosecondInNanoseconds));
            Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(scenario.GetProperty("produced").GetString(), Is.EqualTo(FoldOfAPassOfTheFloatFunctions));
            Assert.That(engine.FMathFloatAccumulated, Is.EqualTo(SumOfAPassOfTheFloatFunctions));
        });
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldEntityIdsAtAThousandOfEachATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, EntityIds).WarmUpTicks, Is.EqualTo(EntityIdsWarmUpTicks));
        Assert.That(Named(scenarios, EntityIds).MeasuredTicks, Is.EqualTo(EntityIdsMeasuredTicks));
        Assert.That(EntityIdsLoad.LiveIds, Is.EqualTo(100_000));
        Assert.That(EntityIdsLoad.ChurnPerTick, Is.EqualTo(1_000));

        // Tightened from the goal's provisional median of 100 us to 1.9x the slowest median of five Release
        // runs on the owner's PC, and the 99th percentile to 2.5x the worst, as rng-draws' budget is. The
        // maximum, which the provisional did not name, is 2.5x the worst tick measured: at 7.5 us a tick the
        // worst tick is the operating system and not the work, and the maximum is also what counts a hitch.
        // A budget may be tightened and never loosened (goal.md, *Performance*; progress.md, T15).
        Assert.That(Named(scenarios, EntityIds).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(14),
            Percentile99: TimeSpan.FromMicroseconds(32),
            Maximum: TimeSpan.FromMicroseconds(300))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldJobsLoadOnOneThreadAndOnEightLimitedToHalfTheOneThreadMedian()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        var onOneThread = Named(scenarios, JobsLoadOnOneThread);
        var onEightThreads = Named(scenarios, JobsLoadOnEightThreads);

        Assert.Multiple(() =>
        {
            Assert.That(onOneThread.Name, Is.EqualTo(JobsLoadOnOneThread));
            Assert.That(onEightThreads.Name, Is.EqualTo(JobsLoadOnEightThreads));
            Assert.That(JobsLoad.ElementsPerTick, Is.EqualTo(1_000_000));
            Assert.That(
                (onOneThread.WarmUpTicks, onOneThread.MeasuredTicks),
                Is.EqualTo((JobsLoadWarmUpTicks, JobsLoadMeasuredTicks)));
            Assert.That(
                (onEightThreads.WarmUpTicks, onEightThreads.MeasuredTicks),
                Is.EqualTo((JobsLoadWarmUpTicks, JobsLoadMeasuredTicks)));
            Assert.That(
                onOneThread.ParallelWork, Is.EqualTo(new ParallelWork(1, JobsLoadChunkSize, JobsLoadChunkCount)));
            Assert.That(
                onEightThreads.ParallelWork, Is.EqualTo(new ParallelWork(8, JobsLoadChunkSize, JobsLoadChunkCount)));

            // The goal's budget: the median with 8 threads is at most half the median with 1 thread
            // (work/m1-jobs/goal.md, *Performance*). The one-thread run is what it is read against and has
            // no such limit of its own.
            Assert.That(onEightThreads.MedianLimit, Is.EqualTo(new MedianLimit(JobsLoadOnOneThread, Percent: 50)));
            Assert.That(onOneThread.MedianLimit, Is.Null);

            // Both count the bytes of the scheduler's other threads, so the report's bytes cover every
            // thread that ran the work; before a pass there are none.
            Assert.That(onOneThread.AllocatedOnOtherThreads?.Invoke(), Is.Zero);
            Assert.That(onEightThreads.AllocatedOnOtherThreads?.Invoke(), Is.Zero);
        });
    }

    // The verb handed the two jobs-load scenarios alone, in the suite's order: the report's fields for a
    // parallel scenario are read from the JSON (goal.md, *Done when*, "Visible"), and the two passes, on 1
    // thread and on 8, fold the same sum.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsJobsLoadOnOneThreadAndOnEight_AndBothFoldTheSameSum()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, JobsLoadOnOneThread, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, JobsLoadOnEightThreads, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), JobsLoadOnOneThread), Named(engine.Scenarios(), JobsLoadOnEightThreads)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var onOneThread = report.RootElement.GetProperty("scenarios")[0];
        var onEightThreads = report.RootElement.GetProperty("scenarios")[1];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(onOneThread.GetProperty("scenario").GetString(), Is.EqualTo(JobsLoadOnOneThread));
            Assert.That(onEightThreads.GetProperty("scenario").GetString(), Is.EqualTo(JobsLoadOnEightThreads));
            Assert.That(onOneThread.GetProperty("parallelWork").GetProperty("threadCount").GetInt32(), Is.EqualTo(1));

            var work = onEightThreads.GetProperty("parallelWork");
            Assert.That(work.GetProperty("threadCount").GetInt32(), Is.EqualTo(8));
            Assert.That(work.GetProperty("chunkSize").GetInt32(), Is.EqualTo(JobsLoadChunkSize));
            Assert.That(work.GetProperty("chunkCount").GetInt32(), Is.EqualTo(JobsLoadChunkCount));

            // The clock stands still, so every time is 0 ns and the ratio of two of them is no number: the
            // limit and what it is read against are there all the same.
            Assert.That(onEightThreads.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
            Assert.That(onEightThreads.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
            Assert.That(onEightThreads.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
            var limit = onEightThreads.GetProperty("medianLimit");
            Assert.That(limit.GetProperty("ofScenario").GetString(), Is.EqualTo(JobsLoadOnOneThread));
            Assert.That(limit.GetProperty("limit").GetDouble(), Is.EqualTo(0.5));
            Assert.That(limit.GetProperty("ratio").ValueKind, Is.EqualTo(JsonValueKind.Null));

            // No byte on the calling thread or on any of the seven workers, over the 101 measured ticks.
            Assert.That(onOneThread.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(onEightThreads.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

            // The sum of the 111 ticks each pass runs, the same on 1 thread and on 8 and on every machine:
            // a pass that skipped a tick, or folded one chunk out of its place, reaches another number.
            Assert.That(onOneThread.GetProperty("produced").GetString(), Is.EqualTo(SumOfAPassOfJobsLoadAsText));
            Assert.That(onEightThreads.GetProperty("produced").GetString(), Is.EqualTo(SumOfAPassOfJobsLoadAsText));
        });
    }

    // The verb handed this scenario alone, as the tests above are: the sum checked below is of its own
    // 10,101 ticks.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfEntityIds_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, EntityIds, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), EntityIds)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {EntityIds}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the IDs the pass's 10,101 ticks allocated, and the same on every machine: an ID is two
        // integers and the fold is 64-bit addition. A reuse counter climbs with every churn of its slot, so a
        // pass that skipped a tick, ran one twice or had part of a tick's loop elided reaches another number.
        Assert.That(engine.EntityIdsAccumulated, Is.EqualTo(SumOfAPassOfEntityIds));

        // And the world is back to the size it churns at, so every tick of the pass cost what the next did.
        Assert.That(engine.EntityIdsLiveCount, Is.EqualTo(EntityIdsLoad.LiveIds));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {SumOfAPassOfEntityIdsAsText}"));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldHashLoadAtAMillionRowsOfFourColumnsAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, HashLoadScenario).WarmUpTicks, Is.EqualTo(HashLoadWarmUpTicks));
        Assert.That(Named(scenarios, HashLoadScenario).MeasuredTicks, Is.EqualTo(HashLoadMeasuredTicks));
        Assert.That(HashLoad.RowsPerTick, Is.EqualTo(1_000_000));
        Assert.That(HashLoad.Columns, Is.EqualTo(4));

        // Tightened from the goal's provisional median of 6.9 ms to 1.9x the slowest median of five Release
        // runs on the owner's PC, and the 99th percentile to 2.5x the worst, as fixed-math's and rng-draws'
        // budgets are; the slowest tick keeps the whole frame. A budget may be tightened and never loosened
        // (goal.md, *Performance*; progress.md, T4).
        Assert.That(Named(scenarios, HashLoadScenario).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(3.3),
            Percentile99: TimeSpan.FromMilliseconds(4.8),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    // The scenario's own line, without running a pass: the suite reports the hash as 16 hex digits, and
    // before any tick that hash is zero. The pass below is what proves the number itself.
    [Test]
    public void Scenarios_HashLoadBeforeAPass_ProducesTheLastHashAsSixteenHexDigits()
    {
        using var engine = new EngineSuite();

        var produced = Named(engine.Scenarios(), HashLoadScenario).Produced?.Invoke();

        Assert.That(produced, Is.EqualTo("0x0000000000000000"));
    }

    // The scenario's own count, without running a pass: the store no tick writes was hashed by no tick.
    [Test]
    public void Scenarios_HashLoadBeforeAPass_CountsNoHashOfTheStoreNoTickWrites()
    {
        using var engine = new EngineSuite();

        var counts = Named(engine.Scenarios(), HashLoadScenario).Counts?.Invoke();

        Assert.That(counts, Is.EqualTo(new Dictionary<string, long>(StringComparer.Ordinal) { [UnwrittenStoreHashCount] = 0 }));
    }

    // Nothing but hash-load, autosave-load, art-load, table-load, content-fingerprint and the scenarios
    // that churn entities counts anything beside its times.
    [Test]
    public void Scenarios_TheOthers_CountNothing()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        string[] thatCount =
            [HashLoadScenario, EntityLoad, CoreLoad, CommandLoad, EngineSuite.ReloadUnderLoadName,
                CoreLoadInSession, CoreLoadRunReport,
                CoreLoadServed, CoreLoadReplay, WithNoDiagnostics, WithCaptureOff, WithCaptureOn, FromContent, FourWorldsAlone,
                FourPeers, SweepLoadSolo, SweepLoad, EngineSuite.PublishLoadNoViewName, EngineSuite.PublishLoadName,
                AutosaveLoad, SpritesLoad, ArtLoad, EngineSuite.WatchLoadNoWatchName, EngineSuite.WatchLoadName,
                CoreLoadDebugRun, CoreLoadInvariants, CoreLoadInvariantsOff, SaveLoad,
                EngineSuite.SaveRemapName, ContentFingerprintName, EngineSuite.TableLoadName,
                EngineSuite.ScreenOpenName];

        var thatCountNothing = scenarios.Where(
            scenario => !thatCount.Contains(scenario.Name, StringComparer.Ordinal));

        Assert.That(thatCountNothing.Select(scenario => scenario.Counts), Is.All.Null);
        Assert.That(thatCountNothing.Count(), Is.EqualTo(scenarios.Length - thatCount.Length));
    }

    // The two scenarios that run a world say what its state came to, through the path a mod's world scenario
    // uses (WorldStateHashes). No module of either registered a store, so the only one either world has is
    // its own store of its entity IDs, which nothing in them ever spawns into: the final state hash is that
    // one store's (work/m1-table-stores-hashing/goal.md, *Done when*, item 6; work/m1-entities/progress.md,
    // T6).
    [TestCase(DiagLoad)]
    [TestCase(ScheduleLoad)]
    public void Scenarios_ThatRunAWorld_GiveItsStateHashesOnceATickHasRun(string name)
    {
        using var engine = new EngineSuite();
        var scenario = Named(engine.Scenarios(), name);
        var tick = scenario.Start(new StandingClock());
        tick(0);

        var hashes = scenario.StateHashes?.Invoke();

        Assert.That(hashes?.Final, Is.EqualTo(NoEntities.FinalStateHashOfAWorldWithNoOtherStore));
        Assert.That(
            hashes?.Stores.Select(store => (store.Store, store.Hash)),
            Is.EqualTo(new[] { (NoEntities.StoreId, NoEntities.Hash) }));
    }

    // Before a pass there is no world, and so no hash to hand over: the report reads the hashes after a pass.
    [TestCase(DiagLoad)]
    [TestCase(ScheduleLoad)]
    public void Scenarios_ThatRunAWorld_HaveNoStateHashesToGiveBeforeAPass(string name)
    {
        using var engine = new EngineSuite();
        var scenario = Named(engine.Scenarios(), name);

        var failure = Assert.Throws<InvalidOperationException>(() => scenario.StateHashes?.Invoke());

        Assert.That(failure.Message, Does.Contain("has not run"));
    }

    [Test]
    public void Scenarios_ThatRunNoWorld_GiveNoStateHashes()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        BenchmarkScenario[] thatRunNoWorld =
        [
            .. new[] { FixedMath, DMath, DecimalMathDouble, DecimalMathFloat, RngDraws, EntityIds,
                HashLoadScenario, FieldImage, LiveQuery, SnapshotQuery }.Select(name => Named(scenarios, name)),
            Named(scenarios, JobsLoadOnOneThread),
            Named(scenarios, JobsLoadOnEightThreads),
        ];

        Assert.That(thatRunNoWorld.Select(scenario => scenario.StateHashes), Is.All.Null);
    }

    // The verb handed this scenario alone, as the tests above are: the hash checked below is of its own last
    // tick.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfHashLoad_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, HashLoadScenario, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), HashLoadScenario)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {HashLoadScenario}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The hash of the 32 MB the pass's last tick, number 105, wrote: a tick number is in every value, so
        // a pass that stopped early, ran a tick too many or hashed before it wrote reaches another number.
        Assert.That(engine.HashLoadLastHash, Is.EqualTo(HashAfterAPassOfHashLoad));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {HashAfterAPassOfHashLoadAsText}"));

        // Every one of the 106 ticks asked for the hash of the store no tick writes, and none hashed it.
        Assert.That(engine.HashLoadUnwrittenStoreHashCount, Is.Zero);
        Assert.That(output.ToString(), Does.Contain($"counted {UnwrittenStoreHashCount} 0"));
        Assert.That(exitCode, Is.Zero);
    }

    // The same pass as JSON: the last tick's hash is the scenario's produced text, and the unwritten store's
    // hash count is a number in a field of its own (goal.md, *Done when*, item 4).
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_CarriesHashLoadsLastHash_AndTheUnwrittenStoresHashCountOfZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, HashLoadScenario, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), HashLoadScenario)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(HashLoadScenario));
        Assert.That(scenario.GetProperty("produced").GetString(), Is.EqualTo(HashAfterAPassOfHashLoadAsText));
        Assert.That(scenario.GetProperty("counts").GetProperty(UnwrittenStoreHashCount).GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        Assert.That(exitCode, Is.Zero);
    }

    // field-image's definition: one 2,048 x 2,048 picture of a grid of whole numbers a tick
    // (work/m2-field-images/goal.md, *Performance*). Its tick is tens of milliseconds, so the tick counts
    // are the millisecond scenarios': an odd measured count puts the median on the middle tick and 101 is
    // the first odd count whose 99th percentile is not the slowest tick.
    private const int FieldImageWarmUpTicks = 5;
    private const int FieldImageMeasuredTicks = 101;

    [Test]
    public void Scenarios_TheEnginesSuite_HoldFieldImageAtATwoThousandCellSquareAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, FieldImage).WarmUpTicks, Is.EqualTo(FieldImageWarmUpTicks));
        Assert.That(Named(scenarios, FieldImage).MeasuredTicks, Is.EqualTo(FieldImageMeasuredTicks));
        Assert.That(FieldImageLoad.SideCells, Is.EqualTo(2_048));

        // Tightened from the goal's provisional second to half of it, which the spike's slowest run came in
        // 4.7x under on a loaded machine. A budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T1).
        Assert.That(Named(scenarios, FieldImage).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(500),
            Percentile99: TimeSpan.FromMilliseconds(500),
            Maximum: TimeSpan.FromMilliseconds(500))));
    }

    // The two scenarios of the suite the zero-byte rule is relaxed for, and the only two, each with the
    // allowance it was measured at: .NET 10 has no deflater that can be reused for a second image, so a
    // picture cannot be made without allocating the compressor's object graph (Q1,
    // work/m2-field-images/questions.md, chosen by the session under the owner's overnight delegation and
    // waiting on his review), and a state query allocates the JSON writer it writes through, which the
    // engine's query API takes no way of reusing (progress.md, T9).
    [Test]
    public void Scenarios_TheEnginesSuite_AllowTheImageAndTheQueryTheBytesTheyWereMeasuredAt()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, FieldImage).BytesAllowedPerTick, Is.EqualTo(512));
        Assert.That(Named(scenarios, LiveQuery).BytesAllowedPerTick, Is.EqualTo(6 * 1_024));

        // Every other scenario of the suite, by name rather than by where it sits in the list, so a
        // scenario added anywhere cannot slip past the rule.
        Assert.That(
            scenarios
                .Where(scenario => scenario.Name is not FieldImage and not LiveQuery)
                .Select(scenario => scenario.BytesAllowedPerTick),
            Is.All.Zero);
        Assert.That(scenarios.Count(scenario => scenario.BytesAllowedPerTick != 0), Is.EqualTo(2));
    }

    // live-query's definition: the default page of a 1,000,000-row by 4-column grid store of a world in
    // this process, timed from the call to the finished JSON (goal.md, *How it is measured*).
    // Its tick is one query of tens of microseconds, so the tick counts are fixed-math's and for its
    // reasons: an odd measured count puts the median on the middle tick, and 101 is the first odd count
    // whose 99th percentile is not the slowest tick.
    private const int LiveQueryWarmUpTicks = 5;
    private const int LiveQueryMeasuredTicks = 101;

    // The goal's budget for a query, in milliseconds (goal.md, *Performance*). A query is one operation
    // rather than a tick of many, so its median, 99th percentile and maximum are the same number, as
    // field-image's are.
    private const double QueryBudgetMilliseconds = 100;

    [Test]
    public void Scenarios_TheEnginesSuite_HoldLiveQueryAtAMillionRowsAndTheQueryBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(Named(scenarios, LiveQuery).WarmUpTicks, Is.EqualTo(LiveQueryWarmUpTicks));
        Assert.That(Named(scenarios, LiveQuery).MeasuredTicks, Is.EqualTo(LiveQueryMeasuredTicks));

        // The store it reads is the shape the goal names, which is hash-load's: a million rows of four
        // columns of eight bytes.
        Assert.That(new AutosaveLoadModule().Rows, Is.EqualTo(HashLoad.RowsPerTick));
        Assert.That(AutosaveLoadModule.Columns, Is.EqualTo(HashLoad.Columns));
        Assert.That(Named(scenarios, LiveQuery).Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(QueryBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(QueryBudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(QueryBudgetMilliseconds))));
    }

    // The verb handed this scenario alone, so the page in the line checked below is of its own queries.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfLiveQuery_AndReportsThePageItAnswered()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, LiveQuery, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), LiveQuery)]);

        Assert.That(error.ToString(), Is.Empty);

        // The rows of the page and the rows of the whole store, read out of the JSON the pass's last query
        // wrote: a pass that answered a page of another size, or whose world held an empty grid, or that
        // never ran a query at all, reaches another line.
        Assert.That(
            output.ToString(),
            Does.Contain($"produced {ScenarioSettings.DefaultPageSize} rows of {HashLoad.RowsPerTick},"));

        // The whole report as the message, as the pass of the whole suite gives it.
        Assert.That(exitCode, Is.Zero, output.ToString());
    }

    // snapshot-query's definition: the default page of autosave-load's large grid, read out of that world's
    // snapshot on a file of its own, timed from opening the file to the finished JSON (goal.md, *How it is
    // measured*). A tick of tens of milliseconds gets one of the short counts the suite uses for them: 21
    // measured ticks put the median on the eleventh, and the slowest tick is its 99th percentile, which is
    // the stricter reading and costs nothing here, because all three of the budget's numbers are the same.
    private const int SnapshotQueryWarmUpTicks = 5;
    private const int SnapshotQueryMeasuredTicks = 21;

    [Test]
    public void Scenarios_TheEnginesSuite_HoldSnapshotQueryAtAutosaveLoadsWorldAndTheQueryBudget()
    {
        using var engine = new EngineSuite();

        var scenario = Named(engine.Scenarios(), SnapshotQuery);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(SnapshotQueryWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(SnapshotQueryMeasuredTicks));

        // Reading a save back is loading and not a tick: a query decompresses the chunks its page sits in
        // into buffers of their own, which the report says and nothing judges (EngineSuite.SnapshotQuery.cs).
        Assert.That(scenario.MayAllocate, Is.True);
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(QueryBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(QueryBudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(QueryBudgetMilliseconds))));
    }

    // The verb handed this scenario alone, so the page and the bytes checked below are its own queries'.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfSnapshotQuery_AndReadsOnlyThePagesOwnChunks()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, SnapshotQuery, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), SnapshotQuery)]);

        Assert.That(error.ToString(), Is.Empty);

        // The page of the large grid, out of the JSON the pass's last query wrote: a pass whose snapshot
        // held an empty grid, or that answered a page of another size, reaches another line.
        Assert.That(
            output.ToString(),
            Does.Contain($"produced {ScenarioSettings.DefaultPageSize} rows of {HashLoad.RowsPerTick},"));

        // A small part of the file for a page of twenty rows: the chunk headers, the snapshot's opening and
        // the chunks the page's rows sit in, which is what this scenario prices (progress.md, T9).
        Assert.That(engine.SnapshotQueryFileBytes, Is.GreaterThan(0));
        Assert.That(engine.SnapshotQueryBytesRead, Is.GreaterThan(0));
        Assert.That(engine.SnapshotQueryBytesRead, Is.LessThan(engine.SnapshotQueryFileBytes / 10));

        // The whole report as the message, as the pass of the whole suite gives it.
        Assert.That(exitCode, Is.Zero, output.ToString());
    }

    // save-load's definition: one save of autosave-load's world read off a file and restored into a world
    // built fresh for the tick, which is the load a player's save costs (goal.md, *Performance*, row 8).
    private const int SaveLoadWarmUpTicks = 2;
    private const int SaveLoadMeasuredTicks = 9;
    private const double SaveLoadBudgetSeconds = 2;

    // Every time the scenario reports: the five stages of a load, and the write and the build it is not
    // charged for, each of which goal.md asks the report to give (*How it is measured*).
    private static readonly string[] SaveLoadTimes =
    [
        "readNanoseconds", "decompressNanoseconds", "checkNanoseconds", "remapNanoseconds",
        "restoreNanoseconds", "saveWriteNanoseconds", "emptyWorldBuildNanoseconds",
    ];

    [Test]
    public void Scenarios_TheEnginesSuite_HoldSaveLoadAtAutosaveLoadsSaveAndTheLoadBudget()
    {
        using var engine = new EngineSuite();

        var scenario = Named(engine.Scenarios(), SaveLoad);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(SaveLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(SaveLoadMeasuredTicks));

        // A load reads a file, decompresses its chunks and grows the stores it restores into: its bytes are
        // its work, which the report prices and nothing judges (EngineSuite.SaveLoad.cs).
        Assert.That(scenario.MayAllocate, Is.True);

        // The whole load - read, decompress, check, remap and restore - in two seconds, on all three of the
        // budget's numbers (goal.md, *Performance*, the load budget).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromSeconds(SaveLoadBudgetSeconds),
            Percentile99: TimeSpan.FromSeconds(SaveLoadBudgetSeconds),
            Maximum: TimeSpan.FromSeconds(SaveLoadBudgetSeconds))));
    }

    // The scenario handed to the verb alone, so the save, the stages and the hashes below are its own loads'.
    // Slow: it writes a save of a world of 100,000 entities and the million-row grid, then loads it eleven
    // times, building a world of its size for each.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheSaveLoadScenario_ReportsEveryStageTheSaveAndAHashOfEveryLoad()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, SaveLoad, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), SaveLoad)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        var counts = scenario.GetProperty("counts");

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(SaveLoad));

        // Every stage of the load has a time of its own in the report, beside the write and the world builds
        // the load was not charged for (goal.md, *How it is measured*). Under this test's standing clock
        // every one of them is zero; the numbers come from a Release pass (progress.md, T10).
        Assert.That(counts.EnumerateObject().Select(static count => count.Name), Is.SupersetOf(SaveLoadTimes));

        // Each measured tick loaded the save and left the world where the save was written, which is what
        // keeps a fast but wrong load from passing.
        Assert.That(counts.GetProperty("loadsMeasured").GetInt64(), Is.EqualTo(SaveLoadMeasuredTicks));
        Assert.That(
            counts.GetProperty("loadsWhoseStateHashMatched").GetInt64(), Is.EqualTo(SaveLoadMeasuredTicks));
        Assert.That(counts.GetProperty("emptyWorldsBuilt").GetInt64(), Is.EqualTo(SaveLoadMeasuredTicks));

        // The save it read and what reading it cost in managed bytes and collections.
        Assert.That(counts.GetProperty("saveBytes").GetInt64(), Is.GreaterThan(0));
        Assert.That(counts.GetProperty("loadAllocatedBytes").GetInt64(), Is.GreaterThan(0));
        Assert.That(counts.GetProperty("collectionsOfGeneration0").GetInt64(), Is.GreaterThanOrEqualTo(0));

        // The comparison itself: produced names the hash each load left the world at beside the save's own,
        // and a load that left it elsewhere would have failed the pass through Faults.
        Assert.That(
            scenario.GetProperty("produced").GetString(),
            Does.Contain("to state hash 0x").And.Contain("saved at 0x"));

        // The whole report as the message, as the pass of the whole suite gives it.
        Assert.That(exitCode, Is.Zero, output.ToString());
    }

    // save-remap's definition: save-load's load again, over a changed pack list and with 100,000 content
    // references in the saved world, so the remap stage has every one of them to rewrite
    // (work/m3-save-pack-changes/goal.md, *Performance*).
    private const long SaveRemapReferences = 100_000;

    [Test]
    public void Scenarios_TheEnginesSuite_HoldSaveRemapAtSaveLoadsTicksAndTheSameLoadBudget()
    {
        using var engine = new EngineSuite();

        var scenario = Named(engine.Scenarios(), EngineSuite.SaveRemapName);

        // The same pass as save-load, so the two scenarios' medians are a load with a remap in it against a
        // load without one. The remap's own 20 ms is judged by the scenario's faults and not by this budget,
        // which covers the whole load as save-load's does.
        Assert.That(scenario.WarmUpTicks, Is.EqualTo(SaveLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(SaveLoadMeasuredTicks));
        Assert.That(scenario.MayAllocate, Is.True);
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromSeconds(SaveLoadBudgetSeconds),
            Percentile99: TimeSpan.FromSeconds(SaveLoadBudgetSeconds),
            Maximum: TimeSpan.FromSeconds(SaveLoadBudgetSeconds))));
    }

    // The scenario handed to the verb alone, so the counts below are its own loads'. Slow: it loads the
    // bench pack's 20,000 defs twice, writes a save of a world of 100,000 entities and the million-row grid,
    // and loads it eleven times, building a world of its size for each.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheSaveRemapScenario_ReportsTheRemapStageAndEveryReferenceBackOnThisRun()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, EngineSuite.SaveRemapName, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), EngineSuite.SaveRemapName)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        var counts = scenario.GetProperty("counts");

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(EngineSuite.SaveRemapName));

        // The remap stage has a time of its own, beside the four other stages and the write and the build the
        // load was not charged for: the cost of the pack change is read off this one number and never out of
        // the load's total (goal.md, *Performance*). Under this test's standing clock every one of them is
        // zero; the numbers come from a Release pass (progress.md, T8).
        Assert.That(counts.EnumerateObject().Select(static count => count.Name), Is.SupersetOf(SaveLoadTimes));

        // Every measured tick loaded the save and came back with all 100,000 references on this run's
        // numbering, none on the saving run's. That is what keeps a remap that skipped references - the one
        // way this measurement could flatter itself - from passing as a fast one.
        Assert.That(counts.GetProperty("loadsMeasured").GetInt64(), Is.EqualTo(SaveLoadMeasuredTicks));
        Assert.That(
            counts.GetProperty("loadsWhoseReferencesCameBackOnThisRun").GetInt64(),
            Is.EqualTo(SaveLoadMeasuredTicks));
        Assert.That(counts.GetProperty("referencesNotOnThisRunsNumbering").GetInt64(), Is.Zero);
        Assert.That(
            counts.GetProperty("referencesRemapped").GetInt64(),
            Is.EqualTo(SaveLoadMeasuredTicks * SaveRemapReferences));

        // No state hash to match: the two runs number the same content differently by design, which is the
        // whole fixture, so the pass judges its loads by their references instead (SavedWorldLoad).
        Assert.That(counts.EnumerateObject().Select(static count => count.Name),
            Has.No.Member("loadsWhoseStateHashMatched"));
        Assert.That(
            scenario.GetProperty("produced").GetString(),
            Does.Contain("references on this run's numbering").And.Contain("over another pack list"));

        // The whole report as the message, as the pass of the whole suite gives it.
        Assert.That(exitCode, Is.Zero, output.ToString());
    }

    [Test]
    public void Scenarios_SerializeLoadBeforeAPass_HasEntityIdsTickCountsAndNoRecordReadBack()
    {
        using var engine = new EngineSuite();

        var scenario = SerializeLoadOf(engine);

        Assert.That(scenario.Name, Is.EqualTo(SerializeLoad));
        Assert.That(scenario.WarmUpTicks, Is.EqualTo(SerializeLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(SerializeLoadMeasuredTicks));
        Assert.That(scenario.Produced?.Invoke(), Is.EqualTo("0"));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldSerializeLoadAtAThousandRecordsATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenario = SerializeLoadOf(engine);

        Assert.That(Cli.SerializeLoad.RecordsPerTick, Is.EqualTo(1_000));

        // Tightened from the goal's provisional median of 100 us to half of it: ten Release runs on the
        // owner's PC measured medians of 14.5 us on a quiet machine and up to 30.7 us with every core the run
        // may use kept busy. The 99th percentile is held to what the goal allowed the median, and the
        // maximum, which the provisional did not name, is entity-ids': the worst tick of a scenario this
        // small is the operating system and not the work. A budget may be tightened and never loosened
        // (work/m2-binary-format/goal.md, *Performance*; progress.md, T8).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(50),
            Percentile99: TimeSpan.FromMicroseconds(100),
            Maximum: TimeSpan.FromMicroseconds(300))));
    }

    // The verb handed this scenario alone, as the tests above are, and asked for JSON: the report an agent
    // reads carries the scenario with its numbers and the baseline it was held beside
    // (work/m2-binary-format/goal.md, *Visibility*).
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsEveryTickOfSerializeLoad_AndReportsItsNumbersAndItsBaseline()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        // A baseline of three different numbers, none of them the nothing a standing clock measures: the
        // baseline in the report is then this one and not the measurement printed twice.
        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, SerializeLoad, new ScenarioBaseline(20_000, 30_000, 90_000));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [SerializeLoadOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(SerializeLoad));
        Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("hitches").GetInt32(), Is.Zero);

        // Exactly 0 bytes over the 10,001 measured ticks, so 0 bytes a record.
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        var baseline = scenario.GetProperty("baseline");
        Assert.That(baseline.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(20_000));
        Assert.That(baseline.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(30_000));
        Assert.That(baseline.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(90_000));

        // Every record of the pass's 10,101 ticks was read back as it was written: a tick throws on the
        // first one that is not. The report says how many, so a reader sees the whole pass ran.
        Assert.That(engine.SerializeLoadRecordsReadBack, Is.EqualTo(10_101_000));
        Assert.That(scenario.GetProperty("produced").GetString(), Is.EqualTo("10101000"));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldPackOrderAtTwoHundredPacksAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = PackOrderOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(PackOrderWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(PackOrderMeasuredTicks));
        Assert.That(PackOrderLoad.Packs, Is.EqualTo(200));
        Assert.That(PackOrderLoad.DependenciesPerPack, Is.EqualTo(3));

        // The median stays at the goal's provisional 50 ms: the measured medians are 22.0 to 26.6 ms over
        // twenty of 22 quiet passes, and the 1.9x convention the other scenarios use would be looser than
        // the goal's own number. The 99th percentile and the maximum are the same tick over 21 measured
        // ticks and both are 2.3x the slowest tick of those passes. A budget may be tightened and never
        // loosened (goal.md, *Performance*; progress.md, T10).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(PackOrderMedianBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(PackOrderPercentile99BudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(PackOrderMaximumBudgetMilliseconds))));
    }

    // Loading is the one kind of work this suite measures that may allocate: it runs as a background job and
    // never inside a tick (docs, design section 4.2). The sweep pair is loading too, a world built for every
    // measured tick, and each holds the ticks of its own worlds to zero bytes itself
    // (EngineSuite.SweepLoad.cs). The two snapshot scenarios are reading a save back, which is loading as
    // well: a query and a comparison decompress the state into buffers of their own. Every other scenario is
    // a tick and says nothing of the sort, so one byte still fails it (the test below).
    [Test]
    public void Scenarios_OfTheEnginesSuite_OnlyTheLoadingOnesMayAllocate()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(
            scenarios.Where(static scenario => scenario.MayAllocate).Select(static scenario => scenario.Name),
            Is.EqualTo(new[]
            {
                PackOrder, ContentRead, ContentLoadName, PatchedContentLoadName, ContentFingerprintName, SweepLoadSolo,
                SweepLoad, SnapshotQuery, SaveLoad, EngineSuite.SaveRemapName, EngineSuite.ScreenOpenName,
                EngineSuite.SnapshotDiffName,
            }));
    }

    [Test]
    public void Scenarios_ATickScenarioOfTheEnginesSuiteThatAllocatedOneByte_StillFailsOnThatByte()
    {
        using var engine = new EngineSuite();
        var fixedMath = Named(engine.Scenarios(), FixedMath);

        // Times inside its budget, so the one byte is the only thing wrong with the pass, and a baseline
        // holding those times, so nothing is said about this machine's history either.
        var ofOneByte = new ScenarioMeasurement(
            MedianNanoseconds: 1_300_000,
            Percentile99Nanoseconds: 1_400_000,
            MaximumNanoseconds: 1_500_000,
            Hitches: 0,
            AllocatedBytes: 1);

        var judgement = ScenarioJudgement.Of(
            fixedMath, ofOneByte, new ScenarioBaseline(1_300_000, 1_400_000, 1_500_000));

        Assert.That(judgement.Passes, Is.False);
        Assert.That(judgement.Failures, Has.Exactly(1).Items);
        Assert.That(
            judgement.Failures[0],
            Is.EqualTo($"{FixedMath}: the measured ticks allocated 1 bytes on the tick's thread, where the "
                + "budget is zero."));
    }

    // The verb handed this scenario alone, as the tests above are: the packs counted below are the ones its
    // own 106 ticks ordered. The pass writes and reads 200 folder packs 106 times, which is seconds of a
    // Debug build and well past the fast tier.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfPackOrder_AndReportsThePacksItOrdered()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, PackOrder, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [PackOrderOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);

        // Its bytes are reported and nothing judges them, so the scenario passes with a count of its own
        // above zero where every tick scenario of the suite would fail.
        Assert.That(output.ToString(), Does.Contain($"ok      {PackOrder}: median 0 ns"));
        Assert.That(output.ToString(), Does.Not.Contain($"{PackOrder}: the measured ticks allocated"));

        // All 200 packs of every tick the pass runs, warm-up and measured: a pass that skipped a tick, ran
        // one twice or ordered a pack short reaches another number, and a tick that could not order them all
        // throws rather than counting them.
        Assert.That(
            engine.PackOrderPacksOrdered,
            Is.EqualTo((long)PackOrderLoad.Packs * (PackOrderWarmUpTicks + PackOrderMeasuredTicks)));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(
            output.ToString(), Does.Contain($"produced {engine.PackOrderPacksOrdered} packs ordered"));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldRulesLoadAtAHundredThousandEvaluationsATickAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = RulesLoadOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(RulesLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(RulesLoadMeasuredTicks));
        Assert.That(RulesLoad.EvaluationsPerTick, Is.EqualTo(100_000));

        // Tightened from the goal's provisional median of 3 ms to 1.9x the slowest median of five Release runs
        // on the owner's PC, and the 99th percentile to 2.5x the worst, as the other scenarios' budgets are;
        // the slowest tick keeps the whole frame. A budget may be tightened and never loosened
        // (work/m3-rules-compile/goal.md, *Performance*; progress.md, T7).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(2.9),
            Percentile99: TimeSpan.FromMilliseconds(4.1),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    // The verb handed this scenario alone, as the tests above are: the fold checked below is of its own 106
    // ticks. Slow: 106 ticks of 100,000 rows are seconds of a Debug build.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfRulesLoad_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, RulesLoadName, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [RulesLoadOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain(
                $"ok      {RulesLoadName}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // Every result of both rules over the pass's 106 ticks, and the same on every machine: a rule is
        // integer arithmetic throughout. A pass that skipped a tick or dropped part of one, or a compiler
        // or evaluator that gives one row another bit, reaches another number.
        Assert.That(engine.RulesLoadAccumulated, Is.EqualTo(FoldOfAPassOfRulesLoad));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {FoldOfAPassOfRulesLoadAsText}"));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldModifierLoadAtAHundredThousandValuesATickAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = ModifierLoadOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(ModifierLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(ModifierLoadMeasuredTicks));
        Assert.That(ModifierLoad.ValuesPerTick, Is.EqualTo(100_000));
        Assert.That(ModifierLoad.ModifiersPerValue, Is.EqualTo(8));

        // The goal's provisional median of 3 ms, with the 99th percentile in rules-load's proportion to its
        // median and the slowest tick keeping the whole frame. A budget may be tightened and never loosened
        // (goal.md, *Performance*).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(3.0),
            Percentile99: TimeSpan.FromMilliseconds(4.3),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    // The verb handed this scenario alone, as the tests above are: the fold checked below is of its own 106
    // ticks. Slow: 106 ticks of 100,000 values with eight modifiers each are seconds of a Debug build.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfModifierLoad_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, ModifierLoadName, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [ModifierLoadOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain(
                $"ok      {ModifierLoadName}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // Every combined value of the pass's 106 ticks, and the same on every machine: combining is integer
        // arithmetic throughout. A pass that skipped a tick or dropped part of one, or a combining that takes
        // the modifiers in another order, reaches another number.
        Assert.That(engine.ModifierLoadAccumulated, Is.EqualTo(FoldOfAPassOfModifierLoad));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {FoldOfAPassOfModifierLoadAsText}"));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldContentReadAtTwentyThousandDefsAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = ContentReadOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(ContentReadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(ContentReadMeasuredTicks));
        Assert.That(ContentReadLoad.Defs, Is.EqualTo(20_000));
        Assert.That(ContentReadLoad.DefTypes, Is.EqualTo(4));
        Assert.That(ContentReadLoad.FieldsPerDef, Is.EqualTo(10));
        Assert.That(ContentReadLoad.ReferencesPerDef, Is.EqualTo(2));

        // The budget T9 measured on the owner's PC; a budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T9).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(ContentReadMedianBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(ContentReadPercentile99BudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(ContentReadMaximumBudgetMilliseconds))));
    }

    // The verb handed this scenario alone, as the tests above are: the defs counted below are the ones its
    // own 16 ticks bound. A pass reads and binds 20,000 defs 16 times, which is many seconds of a Debug
    // build and well past the fast tier.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfContentRead_AndReportsTheDefsItBound()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, ContentRead, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [ContentReadOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);

        // Its bytes are reported and nothing judges them, so the scenario passes with a count of its own
        // above zero where every tick scenario of the suite would fail.
        Assert.That(output.ToString(), Does.Contain($"ok      {ContentRead}: median 0 ns"));
        Assert.That(output.ToString(), Does.Not.Contain($"{ContentRead}: the measured ticks allocated"));

        // All 20,000 defs of every tick the pass runs, warm-up and measured: a pass that skipped a tick, ran
        // one twice or bound a def short reaches another number, and a tick that could not bind them all
        // throws rather than counting them.
        Assert.That(
            engine.ContentReadDefsBound,
            Is.EqualTo((long)ContentReadLoad.Defs * (ContentReadWarmUpTicks + ContentReadMeasuredTicks)));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {engine.ContentReadDefsBound} defs bound"));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldDefsLookupAtAMillionReadsATickAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = DefsLookupOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(DefsLookupWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(DefsLookupMeasuredTicks));
        Assert.That(DefsLookupLoad.ReadsPerTick, Is.EqualTo(1_000_000));

        // A tick and not a load: the reads it measures are the ones a system does inside a tick, so one byte
        // allocated fails it, where content-read's bytes are only reported.
        Assert.That(scenario.MayAllocate, Is.False);
        Assert.That(scenario.BytesAllowedPerTick, Is.Zero);

        // The goal's provisional median, with the 99th percentile and the slowest tick set from T4's
        // measurements; a budget may be tightened and never loosened (work/m3-defs-database/goal.md,
        // *Performance*; progress.md, T4).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(DefsLookupMedianBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(DefsLookupPercentile99BudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(DefsLookupMaximumBudgetMilliseconds))));
    }

    // The verb handed this scenario alone, as the tests above are: the reads counted below are its own 106
    // ticks'. Slow: its start reads and binds 20,000 defs, and 106 million reads are seconds of a Debug build.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfDefsLookup_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, DefsLookup, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [DefsLookupOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);

        // Not one byte over the pass's 106 ticks, which is the rule for a tick scenario: a read by slot
        // allocates nothing (goal.md, *Lookup with no allocation*).
        Assert.That(
            output.ToString(),
            Does.Contain(
                $"ok      {DefsLookup}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // Every read of every tick the pass runs, warm-up and measured: a pass that skipped a tick, ran one
        // twice or dropped part of one reaches another number.
        Assert.That(
            engine.DefsLookupReads,
            Is.EqualTo((long)DefsLookupLoad.ReadsPerTick * (DefsLookupWarmUpTicks + DefsLookupMeasuredTicks)));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {engine.DefsLookupReads} fields read"));
        Assert.That(engine.DefsLookupAccumulated, Is.Not.Zero, "the fold of the fields the pass read");
        Assert.That(exitCode, Is.Zero);
    }

    // By its name and not its place in the suite, as the scenarios above are.
    [Test]
    public void Scenarios_TheEnginesSuite_HoldContentLoadAtTheWholeLoadOfContentReadsPackAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = ContentLoadOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(ContentLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(ContentLoadMeasuredTicks));

        // Loading runs as a background job and never inside a tick (docs, design section 4.2), so its bytes
        // are reported and nothing judges them, as content-read's are.
        Assert.That(scenario.MayAllocate, Is.True);

        // The budget T5 measured on the owner's PC; a budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T5).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(ContentLoadMedianBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(ContentLoadPercentile99BudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(ContentLoadMaximumBudgetMilliseconds))));
    }

    // The verb handed this scenario alone, as the tests above are: the defs and references counted below are
    // the ones its own 16 ticks loaded. A pass loads 20,000 defs 16 times, which is many seconds of a Debug
    // build and well past the fast tier.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfContentLoad_AndReportsWhatItLoaded()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, ContentLoadName, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [ContentLoadOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);

        // Its bytes are reported and nothing judges them, so the scenario passes with a count of its own
        // above zero where every tick scenario of the suite would fail.
        Assert.That(output.ToString(), Does.Contain($"ok      {ContentLoadName}: median 0 ns"));
        Assert.That(
            output.ToString(),
            Does.Not.Contain($"{ContentLoadName}: the measured ticks allocated"));

        // All 20,000 defs and all 40,000 references of every tick the pass runs, warm-up and measured: a
        // pass that skipped a tick, ran one twice or loaded short reaches another number, and a tick whose
        // load reported a fault throws rather than counting anything.
        var ticks = (long)ContentLoadWarmUpTicks + ContentLoadMeasuredTicks;
        Assert.That(engine.ContentLoadDefsBound, Is.EqualTo(ContentReadLoad.Defs * ticks));
        Assert.That(
            engine.ContentLoadReferencesResolved,
            Is.EqualTo((long)ContentReadLoad.Defs * ContentReadLoad.ReferencesPerDef * ticks));

        // And the report says so: a reader of the report sees what the pass loaded without reading the suite.
        Assert.That(output.ToString(), Does.Contain(
            $"produced {engine.ContentLoadDefsBound} defs bound, "
                + $"{engine.ContentLoadReferencesResolved} references resolved"));
        Assert.That(exitCode, Is.Zero);
    }

    // By its name and not its place in the suite, as the scenarios above are.
    [Test]
    public void Scenarios_TheEnginesSuite_HoldPatchedContentLoadAtTheModOverContentReadsPackAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = PatchedContentLoadOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(PatchedContentLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(PatchedContentLoadMeasuredTicks));

        // Loading runs as a background job and never inside a tick (docs, design section 4.2), so its bytes
        // are reported and nothing judges them, as the suite's other loads' are.
        Assert.That(scenario.MayAllocate, Is.True);

        // The goal's own median and the tail T9 set in proportion to content-load's; a budget may be
        // tightened and never loosened (goal.md, *Performance*; progress.md, T9).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(PatchedContentLoadMedianBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(PatchedContentLoadPercentile99BudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(PatchedContentLoadMaximumBudgetMilliseconds))));
    }

    // The verb handed this scenario alone, as the tests above are: the defs and references counted below are
    // the ones its own 16 ticks loaded. A pass loads 24,500 defs 16 times, which is many seconds of a Debug
    // build and well past the fast tier.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfPatchedContentLoad_AndReportsWhatItLoaded()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, PatchedContentLoadName, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [PatchedContentLoadOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);

        // Its bytes are reported and nothing judges them, so the scenario passes with a count of its own
        // above zero where every tick scenario of the suite would fail.
        Assert.That(output.ToString(), Does.Contain($"ok      {PatchedContentLoadName}: median 0 ns"));
        Assert.That(
            output.ToString(),
            Does.Not.Contain($"{PatchedContentLoadName}: the measured ticks allocated"));

        // Every def and every reference of every tick the pass runs, warm-up and measured: a pass that
        // skipped a tick, ran one twice or loaded short reaches another number, and a tick whose load
        // reported a fault throws rather than counting anything.
        var ticks = (long)PatchedContentLoadWarmUpTicks + PatchedContentLoadMeasuredTicks;
        Assert.That(
            engine.PatchedContentLoadDefsBound,
            Is.EqualTo(PatchedContentLoad.DefsBoundPerTick * ticks));
        Assert.That(
            engine.PatchedContentLoadReferencesResolved,
            Is.EqualTo(PatchedContentLoad.ReferencesResolvedPerTick * ticks));

        // And the report says so: a reader of the report sees what the pass loaded without reading the suite.
        Assert.That(output.ToString(), Does.Contain(
            $"produced {engine.PatchedContentLoadDefsBound} defs bound, "
                + $"{engine.PatchedContentLoadReferencesResolved} references resolved"));
        Assert.That(exitCode, Is.Zero);
    }

    // By its name and not its place in the suite, as the scenarios above are.
    [Test]
    public void Scenarios_TheEnginesSuite_HoldContentFingerprintAtThePatchedContentAndItsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = ContentFingerprintOf(engine);

        Assert.That(scenario.WarmUpTicks, Is.EqualTo(ContentFingerprintWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(ContentFingerprintMeasuredTicks));

        // The canonical form the content hash is taken over is written out before it is hashed, which is
        // megabytes of text for a set this size, and a fingerprint is asked for when a game saves, replays
        // or admits a client and never inside a tick: its bytes are reported and nothing judges them, as the
        // suite's loads' are.
        Assert.That(scenario.MayAllocate, Is.True);

        // The median the owner set and the tail T7 set in proportion to content-load's; a budget may be
        // tightened and never loosened (goal.md, *Performance*; progress.md, T7).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(ContentFingerprintMedianBudgetMilliseconds),
            Percentile99: TimeSpan.FromMilliseconds(ContentFingerprintPercentile99BudgetMilliseconds),
            Maximum: TimeSpan.FromMilliseconds(ContentFingerprintMaximumBudgetMilliseconds))));
    }

    // The verb handed this scenario alone, as the tests above are: the fingerprints counted below are the
    // ones its own 16 ticks took. Its start loads 24,500 defs, which is seconds of a Debug build and past
    // the fast tier.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfContentFingerprint_AndReportsWhatItFingerprinted()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, ContentFingerprintName, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [ContentFingerprintOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);

        // Its bytes are reported and nothing judges them, so the scenario passes with a count of its own
        // above zero where every tick scenario of the suite would fail.
        Assert.That(output.ToString(), Does.Contain($"ok      {ContentFingerprintName}: median 0 ns"));
        Assert.That(
            output.ToString(),
            Does.Not.Contain($"{ContentFingerprintName}: the measured ticks allocated"));

        // One fingerprint for every tick the pass runs, warm-up and measured, over all 24,500 defs of the
        // patched set: a pass that skipped a tick or ran one twice reaches another number, and a tick whose
        // content did not load throws rather than fingerprinting anything.
        var ticks = (long)ContentFingerprintWarmUpTicks + ContentFingerprintMeasuredTicks;
        Assert.That(engine.ContentFingerprintsTaken, Is.EqualTo(ticks));
        Assert.That(engine.ContentFingerprintDefs, Is.EqualTo(PatchedContentLoad.DefsBoundPerTick));

        // The number itself, so a reader of the report can compare this machine's content with another's
        // without running anything, and the counts of the two parts beside the content hash.
        Assert.That(engine.ContentFingerprintValue, Is.Not.Zero);
        Assert.That(output.ToString(), Does.Contain(
            $"produced {ticks} fingerprints of {PatchedContentLoad.DefsBoundPerTick} defs, "
                + FormattableString.Invariant($"value 0x{engine.ContentFingerprintValue:X16}")));
        Assert.That(
            output.ToString(),
            Does.Contain($"counted defsFingerprinted {PatchedContentLoad.DefsBoundPerTick}"));
        Assert.That(output.ToString(), Does.Contain("counted packsFingerprinted 2"));
        Assert.That(exitCode, Is.Zero);
    }

    private static BenchmarkScenario ContentFingerprintOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario =>
            string.Equals(scenario.Name, ContentFingerprintName, StringComparison.Ordinal));

    private static BenchmarkScenario PatchedContentLoadOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario =>
            string.Equals(scenario.Name, PatchedContentLoadName, StringComparison.Ordinal));

    private static BenchmarkScenario ContentLoadOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario =>
            string.Equals(scenario.Name, ContentLoadName, StringComparison.Ordinal));

    private static BenchmarkScenario DefsLookupOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario =>
            string.Equals(scenario.Name, DefsLookup, StringComparison.Ordinal));

    private static BenchmarkScenario ContentReadOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario =>
            string.Equals(scenario.Name, ContentRead, StringComparison.Ordinal));

    // By its name and not its place in the suite, as serialize-load is: the suite's order is held by the list
    // of names in the first test above.
    private static BenchmarkScenario PackOrderOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario => string.Equals(scenario.Name, PackOrder, StringComparison.Ordinal));

    // By its name and not its place in the suite: a scenario another goal adds before it moves it, and the
    // suite's order is held by the list of names in the first test above.
    private static BenchmarkScenario SerializeLoadOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario => string.Equals(scenario.Name, SerializeLoad, StringComparison.Ordinal));

    // By its name and not its place in the suite, as serialize-load and pack-order are.
    private static BenchmarkScenario RulesLoadOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario => string.Equals(scenario.Name, RulesLoadName, StringComparison.Ordinal));

    private static BenchmarkScenario ModifierLoadOf(EngineSuite engine) =>
        engine.Scenarios().Single(scenario => string.Equals(scenario.Name, ModifierLoadName, StringComparison.Ordinal));

    [Test]
    public void Scenarios_TheEnginesSuite_HoldEntityLoadAt100000EntitiesAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenario = EntityLoadOf(engine);

        Assert.That(scenario.Name, Is.EqualTo(EntityLoad));
        Assert.That(scenario.WarmUpTicks, Is.EqualTo(EntityLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(EntityLoadMeasuredTicks));
        Assert.That(EntityLoadModule.ScenarioEntities, Is.EqualTo(100_000));
        Assert.That(EntityLoadModule.ScenarioChurnPerTick, Is.EqualTo(1_000));
        Assert.That(EntityLoadModule.Archetypes, Is.EqualTo(4));

        // The owner's provisional median and slowest tick, kept where he set them because the same shape
        // measured 364 to 515 us a tick with five lanes running beside it, and the 99th percentile set at
        // 2.5x the worst that loaded measurement saw; a budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T1 and T9).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(1),
            Percentile99: TimeSpan.FromMilliseconds(1.3),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    // The scenario's own count, without running a pass: no world has been built, so it holds no entity.
    [Test]
    public void Scenarios_EntityLoadBeforeAPass_CountsNoLiveEntity()
    {
        using var engine = new EngineSuite();

        var counts = EntityLoadOf(engine).Counts?.Invoke();

        Assert.That(counts, Is.EqualTo(new Dictionary<string, long>(StringComparer.Ordinal) { [LiveEntityCount] = 0 }));
    }

    // The verb handed this scenario alone, as the passes above are: the world it reports on is its own.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfEntityLoad_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, EntityLoad, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [EntityLoadOf(engine)]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {EntityLoad}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // Every tick of the pass removed as many entities as it spawned, so the world ends at the size it
        // churns at: a lost spawn or a lost removal shows here and in the report's own count.
        Assert.That(engine.EntityLoadLiveCount, Is.EqualTo(EntityLoadModule.ScenarioEntities));
        Assert.That(output.ToString(), Does.Contain($"counted {LiveEntityCount} {EntityLoadModule.ScenarioEntities}"));
        Assert.That(exitCode, Is.Zero);
    }

    // The same pass as JSON: the engine's command step and the two systems in the order they ran with each
    // one's times, the world's final state hash and every store's, and the entities it left alive (goal.md,
    // *Done when*, item 8).
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_CarriesEntityLoadsSystemsItsStateHashesAndItsLiveEntityCount()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, EntityLoad, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [EntityLoadOf(engine)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        var systems = scenario.GetProperty("systems");
        var stores = scenario.GetProperty("storeHashes");

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(EntityLoad));
        Assert.That(
            systems.EnumerateArray().Select(system => system.GetProperty("system").GetString()),
            Is.EqualTo(new[]
            {
                "engine:apply-commands", EntityLoadModule.UpdateId.ToString(), EntityLoadModule.ChurnId.ToString(),
            }));
        Assert.That(systems[1].GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
        Assert.That(systems[1].GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
        Assert.That(systems[1].GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty);
        Assert.That(
            stores.EnumerateArray().Select(store => store.GetProperty("store").GetString()),
            Does.Contain(EntityLoadModule.CounterId.ToString()));
        Assert.That(
            scenario.GetProperty("counts").GetProperty(LiveEntityCount).GetInt64(),
            Is.EqualTo(EntityLoadModule.ScenarioEntities));
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        Assert.That(exitCode, Is.Zero);
    }

    // The verb handed this scenario alone, as the passes above are: the twelve systems of the full-size
    // world in the order they ran with each one's times, the state its last tick left, the entities it left
    // alive and not one byte allocated on its own thread (goal.md, *Done when*, "`core-load` exists at full
    // size" and "Speed").
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsEveryTickOfCoreLoad_AndCarriesItsSystemsHashesAndLiveCount()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, CoreLoad, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(engine.Scenarios(), CoreLoad)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        var systems = scenario.GetProperty("systems");
        var stores = scenario.GetProperty("storeHashes");

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(CoreLoad));

        // The engine's command step, then the fold, the ten visits in order and the churn: the schedule the
        // module declared, after the step every world runs first.
        Assert.That(
            systems.EnumerateArray().Select(system => system.GetProperty("system").GetString()),
            Is.EqualTo(new[]
            {
                DiagWorld.CommandStep,
                CoreLoadModule.FoldSystemId.ToString(),
                CoreLoadModule.VisitId(0).ToString(), CoreLoadModule.VisitId(1).ToString(),
                CoreLoadModule.VisitId(2).ToString(), CoreLoadModule.VisitId(3).ToString(),
                CoreLoadModule.VisitId(4).ToString(), CoreLoadModule.VisitId(5).ToString(),
                CoreLoadModule.VisitId(6).ToString(), CoreLoadModule.VisitId(7).ToString(),
                CoreLoadModule.VisitId(8).ToString(), CoreLoadModule.VisitId(9).ToString(),
                CoreLoadModule.ChurnId.ToString(),
            }));

        // Every store of the world is in the trail of its last tick, since every one of them was written in
        // that tick and the world hashes them all every tick.
        Assert.That(
            stores.EnumerateArray().Select(store => store.GetProperty("store").GetString()),
            Is.EquivalentTo(new[]
            {
                CoreLoadModule.LevelId.ToString(), CoreLoadModule.ExtentId.ToString(),
                CoreLoadModule.WeightId.ToString(), CoreLoadModule.FieldId.ToString(),
                CoreLoadModule.TotalId.ToString(), NoEntities.StoreId.ToString(),
            }));
        Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty);
        Assert.That(engine.CoreLoadCheckpointInterval, Is.EqualTo(1));

        // Every tick removed as many entities as it spawned, so the pass ends at the size it churns at: a
        // lost spawn or removal shows here.
        Assert.That(engine.CoreLoadLiveCount, Is.EqualTo(CoreLoadModule.ScenarioEntities));
        Assert.That(
            scenario.GetProperty("counts").GetProperty(LiveEntityCount).GetInt64(),
            Is.EqualTo(CoreLoadModule.ScenarioEntities));

        // The bytes of every thread that ran the tick: the tick thread's, read by the verb, and the eight
        // pool threads', read by the scenario (goal.md, *Done when*, "Allocation").
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        Assert.That(
            scenario.GetProperty("parallelWork").GetProperty("threadCount").GetInt32(),
            Is.EqualTo(CoreLoadThreads));
        Assert.That(exitCode, Is.Zero);
    }

    // The scenario that runs core-load through econ run's own path - the report recording, log.jsonl and
    // hitch capture all on - handed to the verb after plain core-load, which its allowance is read against
    // (goal.md, *Performance*). The pass leaves no byte allocated on any thread that ran its ticks, its
    // writers never hold more than their flush bound however many ticks it records, and its times are
    // reported as a difference from core-load's of the same pass.
    // Slow: the two passes between them run 2,700 ticks of a world of 100,000 entities.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheRunReportScenario_RecordsEveryTickAtNoAllocationAndReadsAgainstCoreLoad()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, CoreLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, CoreLoadRunReport, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, CoreLoad), Named(scenarios, CoreLoadRunReport)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[1];
        var counts = scenario.GetProperty("counts");

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(CoreLoadRunReport));

        // Every tick of the pass went through the run's own recording, warm-up and measured alike, and the
        // world it ticked is the load's, with the fold its scenario file asks for.
        Assert.That(
            counts.GetProperty(TicksRecorded).GetInt64(),
            Is.EqualTo(CoreLoadWarmUpTicks + CoreLoadMeasuredTicks));
        Assert.That(
            scenario.GetProperty("systems").EnumerateArray()
                .Select(system => system.GetProperty("system").GetString()),
            Does.Contain(CoreLoadModule.FoldSystemId.ToString()));
        Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty);

        // The report is written as the run goes: its writers held the flush bound and the one entry that
        // reached it, and nothing like the bytes of 1,301 ticks of trail (goal.md, *Hitch capture*).
        Assert.That(counts.GetProperty(BytesBuffered).GetInt64(), Is.InRange(1, FlushBoundAndOneEntry));

        // The bytes of every thread that ran the tick, the tick thread's and the eight pool threads'
        // (goal.md, *Done when*, "Hitch capture": exactly 0 bytes a tick with the recording and the capture
        // on).
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

        // Its median and 99th percentile are read against plain core-load's of this same pass.
        Assert.That(
            scenario.GetProperty("addedCost").GetProperty("overScenario").GetString(), Is.EqualTo(CoreLoad));
        Assert.That(exitCode, Is.Zero);
    }

    // core-load's own world and ticks under a serve of its own - the connection file written, the thread
    // that accepts clients up - with nobody connected, and the M1 regression allowance over core-load's
    // median in the same run (goal.md, *Performance*).
    [Test]
    public void Scenarios_TheEnginesSuite_HoldCoreLoadUnderAServeNobodyIsOnAtTheRegressionAllowance()
    {
        using var engine = new EngineSuite();

        var scenario = Named(engine.Scenarios(), CoreLoadServed);

        Assert.Multiple(() =>
        {
            Assert.That(
                (scenario.WarmUpTicks, scenario.MeasuredTicks),
                Is.EqualTo((CoreLoadWarmUpTicks, CoreLoadMeasuredTicks)));

            // The goal gives the host no allowance of its own: hosting a world nobody is asking anything of
            // has to stay inside the regression tolerances of core-load itself, read in the same run.
            Assert.That(
                scenario.AddedCostLimit,
                Is.EqualTo(new AddedCostLimit(CoreLoad, PercentOfItsMedian: 10) { PercentOfItsPercentile99 = 25 }));

            // And its own three times are core-load's, unchanged.
            Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
                Median: TimeSpan.FromMilliseconds(4),
                Percentile99: TimeSpan.FromMilliseconds(6.9),
                Maximum: TimeSpan.FromMilliseconds(13.9))));

            // The same world as core-load's underneath, so the same chunks go to the same eight threads.
            Assert.That(scenario.ParallelWork?.ThreadCount, Is.EqualTo(CoreLoadThreads));
        });
    }

    // The scenario that runs core-load under a serve of its own with no client ever connected, handed to the
    // verb after plain core-load, which its allowance is read against (goal.md, *Performance*). Being
    // reachable costs the world no byte a tick, nobody was on it, and its times are reported as a difference
    // from core-load's of the same pass.
    // Slow: the two passes between them run 2,700 ticks of a world of 100,000 entities.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheServedScenario_HostsEveryTickAtNoAllocationAndReadsAgainstCoreLoad()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, CoreLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, CoreLoadServed, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, CoreLoad), Named(scenarios, CoreLoadServed)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[1];
        var counts = scenario.GetProperty("counts");

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(CoreLoadServed));

        // Every tick of the pass ran with the serve up, warm-up and measured alike, and the world it ticked
        // is the load's.
        Assert.That(
            counts.GetProperty(TicksRecorded).GetInt64(),
            Is.EqualTo(CoreLoadWarmUpTicks + CoreLoadMeasuredTicks));
        Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty);

        // What the scenario measures: nobody ever connected, so its ticks cost what being reachable costs
        // and nothing more. A serve that fell over mid-pass is a fault of its own and fails it.
        Assert.That(counts.GetProperty(ClientsConnected).GetInt64(), Is.Zero);

        // The bytes of every thread that ran the tick, the tick thread's and the eight pool threads'
        // (goal.md, *Done when*, "Speed": zero allocations a tick under econ serve with no client).
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

        // Its median and 99th percentile are read against plain core-load's of this same pass.
        Assert.That(
            scenario.GetProperty("addedCost").GetProperty("overScenario").GetString(), Is.EqualTo(CoreLoad));
        Assert.That(exitCode, Is.Zero);
    }

    // The replay scenario as the suite declares it: the recording core-load-run-report writes earlier in the
    // same pass, played back over that recording's own ticks on the same pool of eight, and held to a tenth
    // over the run that recorded it (goal.md, *Performance*, row 9). A pass of the pair runs some 2,800
    // ticks of a world of 100,000 entities, so its own numbers are measured in Release and recorded in
    // progress.md; what the pass does is the slow test below.
    [Test]
    public void Scenarios_TheReplayScenario_PlaysBackTheRecordedRunsTicksAtATenthOverIt()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        var replay = Named(scenarios, CoreLoadReplay);

        Assert.Multiple(() =>
        {
            // The recorded run's own tick counts, so the two medians of one pass are over the same ticks of
            // the same world and differ in the recording and the playback alone.
            Assert.That(
                (replay.WarmUpTicks, replay.MeasuredTicks),
                Is.EqualTo((CoreLoadWarmUpTicks, CoreLoadMeasuredTicks)));
            Assert.That(replay.Budget, Is.EqualTo(Named(scenarios, CoreLoadRunReport).Budget));
            Assert.That(replay.MedianLimit, Is.EqualTo(new MedianLimit(CoreLoadRunReport, ATenthOver)));

            // A playback splits its world's work across the same pool of eight the recording ran on, and
            // allocates nothing on any of them (goal.md, *Performance*, row 9).
            Assert.That(replay.ParallelWork!.Value.ThreadCount, Is.EqualTo(CoreLoadThreads));
            Assert.That(replay.BytesAllowedPerTick, Is.Zero);
            Assert.That(replay.MayAllocate, Is.False);
        });
    }

    // The replay scenario's pass: core-load recorded through econ run's own path, then that recording read
    // back and played in the same process, both on the suite's pool of eight. Every tick the recording holds
    // is played and compared against its checkpoint, nothing differs, no thread that ran a playback tick
    // allocates a byte, and the playback's median is reported as a share of the recorded run's of the same
    // pass (goal.md, *Performance*, row 9).
    // Slow: the three passes between them run some 4,200 ticks of a world of 100,000 entities.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheReplayScenario_PlaysEveryRecordedTickAtNoAllocationAndReadsAgainstTheRun()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, CoreLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, CoreLoadRunReport, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, CoreLoadReplay, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [
                Named(scenarios, CoreLoad), Named(scenarios, CoreLoadRunReport),
                Named(scenarios, CoreLoadReplay),
            ]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[2];
        var counts = scenario.GetProperty("counts");

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(CoreLoadReplay));

        // Every tick the recorded run measured was played back out of the recording, warm-up and measured
        // alike, and every tick of the recording - its fill ticks too - was held against its checkpoint: a
        // playback that walks past a checkpoint without comparing it has not replayed the run.
        Assert.That(
            counts.GetProperty(TicksPlayed).GetInt64(),
            Is.EqualTo(CoreLoadWarmUpTicks + CoreLoadMeasuredTicks));
        Assert.That(
            counts.GetProperty(CheckpointsCompared).GetInt64(),
            Is.EqualTo(CoreLoadFillTicks + CoreLoadWarmUpTicks + CoreLoadMeasuredTicks));

        // The world the playback ticked is the load's, with the fold its scenario file asks for, and it ends
        // on a state the pass can read.
        Assert.That(
            scenario.GetProperty("systems").EnumerateArray()
                .Select(system => system.GetProperty("system").GetString()),
            Does.Contain(CoreLoadModule.FoldSystemId.ToString()));
        Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty);

        // The recording was read from the file the run wrote, and the bytes and the nanoseconds it cost to
        // read it and build its world are reported beside the ticks. The verb's clock stands still in this
        // pass, so both times read 0 here; their measured numbers are in progress.md.
        Assert.That(counts.GetProperty(ReplayBytes).GetInt64(), Is.GreaterThan(0));
        Assert.That(counts.TryGetProperty(ReplayReadNanoseconds, out _), Is.True);
        Assert.That(counts.TryGetProperty(WorldBuiltNanoseconds, out _), Is.True);

        // The bytes of every thread that ran a playback tick, the tick thread's and the eight pool threads'.
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

        // Its median is read against the recorded run of this same pass, not against a number from another.
        Assert.That(
            scenario.GetProperty("medianLimit").GetProperty("ofScenario").GetString(),
            Is.EqualTo(CoreLoadRunReport));
        Assert.That(exitCode, Is.Zero);
    }

    // The replay scenario measured in a process that measures nothing else, which is what a suite run gives
    // it now that each scenario is measured in a child of its own: no other scenario ran here, so there is no
    // recording of another pass to play back and the scenario records the run it plays itself
    // (work/speed-test-isolation/progress.md, T9).
    // Slow: the pass records some 1,300 ticks of a world of 100,000 entities and then plays them back.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheReplayScenarioAloneInItsProcess_RecordsTheRunItPlaysBackItself()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, CoreLoadReplay, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        // The three times a child is handed for the run its limit is read against, as the parent hands them
        // over when that run was measured in a child before it (BenchCommand.Children).
        var exitCode = Program.Run(
            [
                "bench", "engine", "--json", "--baselines", path,
                "--measured-earlier", $"{CoreLoadRunReport}=100000000,100000000,100000000",
            ],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, CoreLoadReplay)]);

        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            scenario.GetProperty("failures").EnumerateArray().Select(failure => failure.GetString()),
            Is.Empty);

        // Every tick of the recording it made was played back, which is what says the recording is its own
        // and whole: a pass that found none would have thrown instead.
        Assert.That(
            scenario.GetProperty("counts").GetProperty(TicksPlayed).GetInt64(),
            Is.EqualTo(CoreLoadWarmUpTicks + CoreLoadMeasuredTicks));
        Assert.That(exitCode, Is.Zero);
    }

    // The sweep pair as the suite declares it: 32 worlds a pass, no warm-up world, and the sweep's median
    // world held to a tenth over the same world run alone earlier in the same pass (goal.md, *Performance*).
    // A pass of the pair is 64 full-size worlds, minutes of work on the owner's PC and far past what a
    // hosted runner may spend, so the pair's own numbers are measured in Release and recorded in
    // progress.md (questions.md, A1 of work/m1-jobs); that a swept world matches the same seed run alone is
    // proved at a size the suite can run by SweepCommandTests.
    [Test]
    public void Scenarios_TheSweepPair_Run32WorldsAndHoldTheSweepToATenthOverThemRunAlone()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        var solo = Named(scenarios, SweepLoadSolo);
        var swept = Named(scenarios, SweepLoad);

        Assert.Multiple(() =>
        {
            Assert.That((solo.WarmUpTicks, solo.MeasuredTicks), Is.EqualTo((0, SweptWorlds)));
            Assert.That((swept.WarmUpTicks, swept.MeasuredTicks), Is.EqualTo((0, SweptWorlds)));
            Assert.That(solo.MedianLimit, Is.Null);
            Assert.That(swept.MedianLimit, Is.EqualTo(new MedianLimit(SweepLoadSolo, ATenthOver)));

            // Both split their worlds' work across the one pool of eight the suite's core-load scenarios run
            // on, which is the pool the goal states the sweep's budget over.
            Assert.That(swept.ParallelWork!.Value.ThreadCount, Is.EqualTo(CoreLoadThreads));
            Assert.That(solo.ParallelWork!.Value.ThreadCount, Is.EqualTo(CoreLoadThreads));
        });
    }

    // Every scenario of the suite that ticks a world answers for its systems and for its state, and no other
    // one does: a world scenario added without those two would be missing from one of the lists below
    // (goal.md, *Done when*, "Visibility"). What the two fields hold for one scenario is in the passes above.
    [Test]
    public void Scenarios_OfTheEnginesSuiteThatTickAWorld_AllReportTheirSystemsAndTheirStateHashes()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        // The two scenarios of the transcendental functions answer for their parts through the same field,
        // each function in the place a world's system is, which is how their per-function times reach the
        // report (work/m2-decimal-math/goal.md, *Visibility*; progress.md, T9). They tick no world, so they
        // are in this list and not in the one below it.
        string[] withTheFunctions = [DiagLoad, DecimalMathDouble, DecimalMathFloat, .. WorldScenarios[1..]];
        Assert.That(
            scenarios.Where(scenario => scenario.Systems is not null).Select(scenario => scenario.Name),
            Is.EqualTo(withTheFunctions));
        Assert.That(
            scenarios.Where(scenario => scenario.StateHashes is not null).Select(scenario => scenario.Name),
            Is.EqualTo(WorldScenarios));
    }

    // The three world scenarios the other children added, handed to the verb together and asked for JSON:
    // each one's report carries the order its systems ran in, each system's three times and the final state
    // hash of the world it ran (goal.md, *Done when*, "Visibility"). core-load's own pass is the test above.
    // Slow: between them these three run over 20,000 ticks, one of a world of 100,000 entities.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheOtherWorldScenariosOfTheSuite_EachCarryTheirSystemsAndTheirFinalStateHash()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, DiagLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, ScheduleLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, EntityLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, DiagLoad), Named(scenarios, ScheduleLoad), Named(scenarios, EntityLoad)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var reported = report.RootElement.GetProperty("scenarios");

        Assert.Multiple(() =>
        {
            Assert.That(
                reported.EnumerateArray().Select(scenario => scenario.GetProperty("scenario").GetString()),
                Is.EqualTo(new[] { DiagLoad, ScheduleLoad, EntityLoad }));
            foreach (var scenario in reported.EnumerateArray())
            {
                AssertCarriesItsWorldsThreeFields(scenario);
            }

            Assert.That(exitCode, Is.Zero);
        });
    }

    // The three fields a scenario that ticked a world carries: its systems in run order, each with the three
    // numbers every time in a report is given in, and the world's final state hash with the store hashes it
    // was folded from. On a standing clock every time is 0 ns, so what is held here is that the fields are
    // there for every system; what the numbers mean is held by the passes above and by WorldSystemTimesTests.
    private static void AssertCarriesItsWorldsThreeFields(JsonElement scenario)
    {
        var systems = scenario.GetProperty("systems");
        var name = scenario.GetProperty("scenario").GetString();
        Assert.That(systems.GetArrayLength(), Is.GreaterThan(0), name);
        foreach (var system in systems.EnumerateArray())
        {
            Assert.That(system.GetProperty("system").GetString(), Is.Not.Empty, name);
            Assert.That(system.GetProperty("medianNanoseconds").GetInt64(), Is.Zero, name);
            Assert.That(system.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero, name);
            Assert.That(system.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero, name);
        }

        Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty, name);
        Assert.That(scenario.GetProperty("storeHashes").GetArrayLength(), Is.GreaterThan(0), name);
    }

    // Every number of the scenario is one the suite passes in and none is read off the machine: the size,
    // the churn and the field store are the module's own constants, and the threads and the chunk size the
    // scenario hands its world are in the parallel work it reports (goal.md, *Done when*, "`core-load`
    // exists at full size").
    [Test]
    public void Scenarios_TheEnginesSuite_HoldCoreLoadAtItsFullSizeOnEightThreadsAndTheEpicsBudget()
    {
        using var engine = new EngineSuite();

        var scenario = Named(engine.Scenarios(), CoreLoad);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name, Is.EqualTo(CoreLoad));
            Assert.That(
                (scenario.WarmUpTicks, scenario.MeasuredTicks),
                Is.EqualTo((CoreLoadWarmUpTicks, CoreLoadMeasuredTicks)));
            Assert.That(scenario.MeasuredTicks, Is.GreaterThanOrEqualTo(1_000));
            Assert.That(CoreLoadModule.ScenarioEntities, Is.EqualTo(100_000));
            Assert.That(CoreLoadModule.ScenarioChurnPerTick, Is.EqualTo(1_000));
            Assert.That(CoreLoadModule.ScenarioFieldRows, Is.EqualTo(65_536));
            Assert.That(CoreLoadModule.Archetypes, Is.EqualTo(4));
            Assert.That(CoreLoadModule.VisitSystems, Is.EqualTo(10));
            Assert.That(CoreLoadModule.ScenarioChunkSize, Is.EqualTo(CoreLoadChunkSize));
            Assert.That(
                scenario.ParallelWork,
                Is.EqualTo(new ParallelWork(CoreLoadThreads, CoreLoadChunkSize, CoreLoadChunkCount)));

            // The eight pool threads' bytes are counted by the scenario itself, since no thread can read
            // another's count: the report's bytes then cover every thread that ran the tick. Before a pass
            // the workers have run nothing of it.
            Assert.That(scenario.AllocatedOnOtherThreads?.Invoke(), Is.Zero);

            // The epic's provisional budget, left where the owner set it: the measurement that could tighten
            // it was taken while the owner's games and other lanes ran on this PC (progress.md, T2).
            Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
                Median: TimeSpan.FromMilliseconds(4),
                Percentile99: TimeSpan.FromMilliseconds(6.9),
                Maximum: TimeSpan.FromMilliseconds(13.9))));
        });
    }

    // The goal's *Performance* shape, read off the three scenarios without running them: the same world and
    // the same ticks as core-load, so the medians of one pass are read against each other, the ten rules'
    // median held to the cost measured on this machine over the same world checking none of them, and the
    // off path held to a tenth over plain core-load (goal.md, *Performance*; the owner re-set the
    // invariants-on share from a fresh measurement, questions.md Q3/A-answer).
    [Test]
    public void Scenarios_TheEnginesSuite_HoldTheRuleCheckingCoreLoadsAtTheirMeasuredCostOverTheWorldTheyAreReadAgainst()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.Multiple(() =>
        {
            foreach (var name in new[] { CoreLoadDebugRun, CoreLoadInvariants, CoreLoadInvariantsOff })
            {
                var scenario = Named(scenarios, name);
                Assert.That(
                    (scenario.WarmUpTicks, scenario.MeasuredTicks),
                    Is.EqualTo((CoreLoadWarmUpTicks, CoreLoadMeasuredTicks)), name);
                Assert.That(
                    scenario.ParallelWork,
                    Is.EqualTo(new ParallelWork(CoreLoadThreads, CoreLoadChunkSize, CoreLoadChunkCount)), name);
                Assert.That(scenario.AllocatedOnOtherThreads?.Invoke(), Is.Zero, name);
                Assert.That(scenario.BytesAllowedPerTick, Is.Zero, name);
            }

            // The ten rules are the number the goal's row names, and what they may add is what checking
            // them costs on the owner's PC: three tenths of the median the same world measures while it
            // checks no rule, which the owner's answer to Q3 re-set from the goal row's tenth
            // (work/m2-tooling-acceptance/questions.md).
            Assert.That(CoreLoadModule.ScenarioFieldBoundInvariants, Is.EqualTo(10));
            Assert.That(
                Named(scenarios, CoreLoadInvariants).AddedCostLimit,
                Is.EqualTo(new AddedCostLimit(CoreLoadDebugRun, PercentOfItsMedian: 30)));
            Assert.That(Named(scenarios, CoreLoadDebugRun).AddedCostLimit, Is.Null);

            // The off path is the tick players get, so it keeps core-load's own budget as well as the median
            // half of the tolerance a baseline is read against.
            Assert.That(
                Named(scenarios, CoreLoadInvariantsOff).AddedCostLimit,
                Is.EqualTo(new AddedCostLimit(CoreLoad, PercentOfItsMedian: 10)));
            Assert.That(
                Named(scenarios, CoreLoadInvariantsOff).Budget,
                Is.EqualTo(Named(scenarios, CoreLoad).Budget));
        });
    }

    // What each variant's world was really built to do, read off the world its own start made: the debug run
    // checks every tick and has no rule to check, the goal's scenario checks its ten every tick, and the off
    // path has the ten registered and checks nothing at all (goal.md, *Performance*). Slow: three worlds of
    // 100,000 entities, each filled by a hundred ticks of its own churn.
    [Test]
    [Category("Slow")]
    public void Scenarios_TheRuleCheckingCoreLoads_BuildTheirWorldsToCheckWhatTheirNamesSay()
    {
        using var engine = new EngineSuite();
        var scenarios = engine.Scenarios();

        foreach (var name in new[] { CoreLoadDebugRun, CoreLoadInvariants, CoreLoadInvariantsOff })
        {
            _ = Named(scenarios, name).Start(new StandingClock());
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                Named(scenarios, CoreLoadDebugRun).Counts?.Invoke(),
                Is.EqualTo(TheWorldHeld(invariants: 0, checkInterval: 1)));
            Assert.That(
                Named(scenarios, CoreLoadInvariants).Counts?.Invoke(),
                Is.EqualTo(TheWorldHeld(CoreLoadModule.ScenarioFieldBoundInvariants, checkInterval: 1)));
            Assert.That(
                Named(scenarios, CoreLoadInvariantsOff).Counts?.Invoke(),
                Is.EqualTo(TheWorldHeld(CoreLoadModule.ScenarioFieldBoundInvariants, checkInterval: 0)));
        });
    }

    // Every number of the scenario is one the suite passes in: its load is core-load's plus the module's
    // own thousand commands and ten thousand events a tick, its ticks are core-load's so the two medians are
    // read against each other, and its allowance over core-load is the epic's millisecond (goal.md,
    // *Performance*).
    [Test]
    public void Scenarios_TheEnginesSuite_HoldCommandLoadAtCoreLoadsSizeWithTheEpicsAllowanceOverIt()
    {
        using var engine = new EngineSuite();

        var scenario = Named(engine.Scenarios(), CommandLoad);

        Assert.Multiple(() =>
        {
            Assert.That(
                (scenario.WarmUpTicks, scenario.MeasuredTicks),
                Is.EqualTo((CoreLoadWarmUpTicks, CoreLoadMeasuredTicks)));
            Assert.That(CommandLoadModule.OrdersPerTick, Is.EqualTo(1_000));
            Assert.That(CommandLoadModule.RejectedPerTick, Is.EqualTo(100));
            Assert.That(CommandLoadModule.EventsPerTick, Is.EqualTo(10_000));

            // The one number the epic's table gives this child: what its commands and events may add to
            // core-load's median, in the same run, as a time and not as a share of that median.
            Assert.That(
                scenario.AddedCostLimit,
                Is.EqualTo(new AddedCostLimit(CoreLoad, TimeSpan.FromMilliseconds(1))));

            // Its own three times are core-load's budget plus that millisecond: the epic gives it no budget
            // of its own beyond what it may add.
            Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
                Median: TimeSpan.FromMilliseconds(5),
                Percentile99: TimeSpan.FromMilliseconds(7.9),
                Maximum: TimeSpan.FromMilliseconds(14.9))));

            // The same world as core-load's underneath, so the same chunks go to the same eight threads; the
            // command module's two systems run on the tick's own thread.
            Assert.That(
                scenario.ParallelWork,
                Is.EqualTo(new ParallelWork(CoreLoadThreads, CoreLoadChunkSize, CoreLoadChunkCount)));
            Assert.That(scenario.AllocatedOnOtherThreads?.Invoke(), Is.Zero);
        });
    }

    // core-load and command-load handed to the verb as a pair, which is how the allowance is read: the
    // second one's report carries what its measured ticks applied, rejected, published and read, the
    // difference from the first one's median, and not one byte allocated on the tick thread or the eight
    // workers (goal.md, *Done when*, item 8). Slow: two full-size worlds of 1,301 ticks each.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsCommandLoadAfterCoreLoad_AndCarriesItsCommandAndEventCounts()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, CoreLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, CommandLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, CoreLoad), Named(scenarios, CommandLoad)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[1];
        var counts = scenario.GetProperty("counts");

        Assert.Multiple(() =>
        {
            Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(CommandLoad));

            // Nine in ten of the thousand commands of every measured tick applied, and the tenth refused:
            // the warm-up ticks did the same work and are not in these numbers.
            Assert.That(
                counts.GetProperty(CommandsApplied).GetInt64(),
                Is.EqualTo((long)CoreLoadMeasuredTicks
                    * (CommandLoadModule.OrdersPerTick - CommandLoadModule.RejectedPerTick)));
            Assert.That(
                counts.GetProperty(CommandsRejected).GetInt64(),
                Is.EqualTo((long)CoreLoadMeasuredTicks * CommandLoadModule.RejectedPerTick));
            Assert.That(
                counts.GetProperty(CommandsRejected).GetInt64() * 10,
                Is.EqualTo((long)CoreLoadMeasuredTicks * CommandLoadModule.OrdersPerTick));

            // And every one of the ten thousand events of those ticks was published and read.
            Assert.That(
                counts.GetProperty(SimEventsPublished).GetInt64(),
                Is.EqualTo((long)CoreLoadMeasuredTicks * CommandLoadModule.EventsPerTick));
            Assert.That(
                counts.GetProperty(SimEventsRead).GetInt64(),
                Is.EqualTo((long)CoreLoadMeasuredTicks * CommandLoadModule.EventsPerTick));

            // The state its commands and events left, which says the ticks really ran.
            Assert.That(scenario.GetProperty("produced").GetString(), Is.Not.Empty);
            Assert.That(scenario.GetProperty("finalStateHash").GetString(), Is.Not.Empty);

            // The difference from core-load's median, read against the millisecond it may add. On a standing
            // clock both medians are 0 ns, so the difference is 0 and the allowance holds.
            Assert.That(
                scenario.GetProperty("addedCost").GetProperty("overScenario").GetString(), Is.EqualTo(CoreLoad));
            Assert.That(
                scenario.GetProperty("addedCost").GetProperty("allowedMedianNanoseconds").GetInt64(),
                Is.EqualTo(1_000_000));

            // The bytes of every thread that ran the tick: the tick thread's, read by the verb, and the
            // eight pool threads', read by the scenario.
            Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(exitCode, Is.Zero);
        });
    }

    // core-load's own world and ticks, played inside a one-player loopback session with the command log
    // recording, and the 50 us the session may add to that world's median in the same run (goal.md,
    // *Performance*).
    [Test]
    public void Scenarios_TheEnginesSuite_HoldCoreLoadInASessionAtItsSizeWithTheGoalsAllowanceOverIt()
    {
        using var engine = new EngineSuite();

        var scenario = Named(engine.Scenarios(), CoreLoadInSession);

        Assert.Multiple(() =>
        {
            Assert.That(
                (scenario.WarmUpTicks, scenario.MeasuredTicks),
                Is.EqualTo((CoreLoadWarmUpTicks, CoreLoadMeasuredTicks)));

            // The one number goal.md's table gives this scenario: what the session path may add to
            // core-load's median, in the same run, as a time and not as a share of that median.
            Assert.That(
                scenario.AddedCostLimit, Is.EqualTo(new AddedCostLimit(CoreLoad, TheSessionMayAdd)));

            // Its own three times are core-load's budget plus that 50 us: the goal gives it no budget of its
            // own beyond what it may add.
            Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
                Median: TimeSpan.FromMilliseconds(4) + TheSessionMayAdd,
                Percentile99: TimeSpan.FromMilliseconds(6.9) + TheSessionMayAdd,
                Maximum: TimeSpan.FromMilliseconds(13.9) + TheSessionMayAdd)));

            // The same world as core-load's underneath, so the same chunks go to the same eight threads; the
            // session's own work runs on the tick's own thread.
            Assert.That(
                scenario.ParallelWork,
                Is.EqualTo(new ParallelWork(CoreLoadThreads, CoreLoadChunkSize, CoreLoadChunkCount)));
            Assert.That(scenario.AllocatedOnOtherThreads?.Invoke(), Is.Zero);

            // Before a pass nothing has been played: no turn gathered and no command recorded.
            Assert.That(
                scenario.Counts?.Invoke(),
                Is.EqualTo(new Dictionary<string, long>(StringComparer.Ordinal)
                {
                    [TurnsGathered] = 0,
                    [CommandsRecorded] = 0,
                }));
            Assert.That(
                (engine.CoreLoadInSessionSlotCount, engine.CoreLoadInSessionTurnDelay), Is.EqualTo((0, 0)));
        });
    }

    // core-load and core-load-in-session handed to the verb as a pair, which is how the 50 us is read: the
    // second one's report carries a turn for every tick of the pass, a log of no commands - core-load's
    // world has no command type, so there is nothing to record - the difference from core-load's median, and
    // not one byte allocated on the tick thread or the eight workers. Its world ends at core-load's own
    // final state hash: playing a world inside a session changes nothing about what that world does
    // (goal.md, *Done when*, "Every run inside a session"). Slow: two full-size worlds of 1,301 ticks each.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsCoreLoadInASessionAfterCoreLoad_AndLeavesTheSameStateHash()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, CoreLoad, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, CoreLoadInSession, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, CoreLoad), Named(scenarios, CoreLoadInSession)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var directly = report.RootElement.GetProperty("scenarios")[0];
        var played = report.RootElement.GetProperty("scenarios")[1];
        var counts = played.GetProperty("counts");

        Assert.Multiple(() =>
        {
            Assert.That(played.GetProperty("scenario").GetString(), Is.EqualTo(CoreLoadInSession));

            // A turn for every tick of the pass, warm-up ticks included: no tick ran without one.
            Assert.That(
                counts.GetProperty(TurnsGathered).GetInt64(),
                Is.EqualTo((long)CoreLoadWarmUpTicks + CoreLoadMeasuredTicks));
            Assert.That(counts.GetProperty(CommandsRecorded).GetInt64(), Is.Zero);

            // And a log was there to record into: this world has no command type, so a count of none is what
            // a session with no log at all would report too (progress.md, T6).
            Assert.That(engine.CoreLoadInSessionRecordsCommands, Is.True);

            // The same world, played rather than stepped, comes to the same state.
            Assert.That(
                played.GetProperty("finalStateHash").GetString(),
                Is.EqualTo(directly.GetProperty("finalStateHash").GetString()));
            Assert.That(
                (engine.CoreLoadInSessionSlotCount, engine.CoreLoadInSessionTurnDelay), Is.EqualTo((1, 1)));

            // The difference from core-load's median, read against the 50 us it may add. On a standing clock
            // both medians are 0 ns, so the difference is 0 and the allowance holds.
            Assert.That(
                played.GetProperty("addedCost").GetProperty("overScenario").GetString(), Is.EqualTo(CoreLoad));
            Assert.That(
                played.GetProperty("addedCost").GetProperty("allowedMedianNanoseconds").GetInt64(),
                Is.EqualTo(50_000));

            // The bytes of every thread that ran the tick: the tick thread's, read by the verb, and the
            // eight pool threads', read by the scenario.
            Assert.That(played.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(exitCode, Is.Zero);
        });
    }

    // By its name and not its place in the suite, as the two scenarios above are: the suite's order is
    // held by the list of names in the first test above.
    private static BenchmarkScenario EntityLoadOf(EngineSuite engine) => Named(engine.Scenarios(), EntityLoad);

    // A scenario by its name and not its place in the suite, which grows as goals add scenarios: the suite's
    // order is held by the list of names in the first test above alone.
    // The rendering suite's scene, at the shape and the budget goal.md states for it. Its pass is not run
    // here: a thousand frames of 100,000 sprites at 2,560 by 1,440 needs a GPU and takes seconds, so the run
    // that proves the budget is the owner's own (work/m4-render-core/progress.md, T8), and the scene's own
    // frame is tested in Economicon.Cli.Rendering.Tests.
    [Test]
    public void Scenarios_TheEnginesRenderSuite_HoldSpritesLoadAtItsSceneAndBudget()
    {
        using var engine = new EngineSuite();

        var spritesLoad = Named(engine.Scenarios(), SpritesLoad);

        Assert.That(spritesLoad.Counts?.Invoke()["peak-unfinished-frames"], Is.Zero);
        Assert.That(spritesLoad.Name, Is.EqualTo("engine-render:sprites-load"));
        Assert.That(spritesLoad.WarmUpTicks, Is.EqualTo(60));

        // At least the thousand frames goal.md asks for, and an odd count, so the median is a frame that
        // really ran rather than the lower of two.
        Assert.That(spritesLoad.MeasuredTicks, Is.EqualTo(1_001));
        // The median the owner set from T8's measurements (questions.md, Q2); the 99th percentile and the
        // maximum are design section 9's own and were never provisional.
        Assert.That(spritesLoad.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(4),
            Percentile99: TimeSpan.FromMilliseconds(6.9),
            Maximum: TimeSpan.FromMilliseconds(13.9))));

        // The bench's own rule, with no allowance: a frame of the scene allocates nothing on the frame thread
        // and nothing on the renderer's upload thread either (goal.md, *Zero allocation and benchmark*).
        Assert.That(spritesLoad.BytesAllowedPerTick, Is.Zero);
        Assert.That(spritesLoad.MayAllocate, Is.False);
        Assert.That(spritesLoad.AllocatedOnOtherThreads is not null, Is.True);
        Assert.That(spritesLoad.AllocatedOnOtherThreads?.Invoke(), Is.Zero);

        // The scenario of the two suites that econ bench --pictures has a frame to save: the picture itself
        // is written where the scene is (Economicon.Cli.Rendering.Tests), and asked for before a pass has
        // run it refuses rather than writing a picture of nothing.
        Assert.That(spritesLoad.SavePicture is not null, Is.True);
        Assert.That(
            () => spritesLoad.SavePicture?.Invoke("never-written.png"),
            Throws.InvalidOperationException.With.Message.Contains(SpritesLoad));
    }

    // The engine brings two suites, and econ bench runs the scenarios of the one it was asked for: so a pass
    // of the engine suite draws nothing and still runs on a machine with no GPU driver, while the scenes that
    // need one are reached only by asking for the rendering suite (questions.md, A5).
    [Test]
    public void Scenarios_TheEngineBrings_AreTwoSuites_AndOnlyTheRenderingOneDraws()
    {
        using var engine = new EngineSuite();

        var bySuite = engine.Scenarios()
            .GroupBy(scenario => scenario.Name[..scenario.Name.IndexOf(':', StringComparison.Ordinal)], StringComparer.Ordinal)
            .ToDictionary(suite => suite.Key, suite => suite.Select(scenario => scenario.Name).ToArray(), StringComparer.Ordinal);

        Assert.That(bySuite.Keys, Is.EquivalentTo(new[] { EngineSuite.Name, EngineSuite.RenderSuiteName }));
        Assert.That(bySuite[EngineSuite.RenderSuiteName], Is.EqualTo(new[] { SpritesLoad, ArtLoad }));
        Assert.That(bySuite[EngineSuite.Name], Has.Length.EqualTo(engine.Scenarios().Length - 2));
    }

    private static BenchmarkScenario Named(BenchmarkScenario[] scenarios, string name) =>
        scenarios.Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));

    // What a rule-checking variant's report says its world held once the variant has started: the entities
    // its fill left, the rules it registered and how many ticks apart it checks them.
    private static Dictionary<string, long> TheWorldHeld(int invariants, int checkInterval) =>
        new(StringComparer.Ordinal)
        {
            [LiveEntityCount] = CoreLoadModule.ScenarioEntities,
            [InvariantCount] = invariants,
            [CheckIntervalCount] = checkInterval,
        };
}
