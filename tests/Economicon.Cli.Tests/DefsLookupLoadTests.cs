// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The load `engine:defs-lookup` measures: a tick that reads one field of a def by its slot, out of the
/// database the `content-read` pack's 20,000 defs leave behind, and the count and fold those reads leave.
/// </summary>
// Writing and loading a pack of 20,000 defs is well past a fast test's 1 s budget, as content-read's own
// tests are (.claude/rules/tests.md). Apart from the fixtures that run in parallel: one of these measures
// allocation (Allocation.Measure).
[Category("Slow")]
[NonParallelizable]
public class DefsLookupLoadTests
{
    // The reads these tests run a tick. The loop's shape - what it allocates and which slots it reads - is
    // the same at any size, so a thousand reads prove it; the scenario's own million is pinned by
    // EngineSuiteTests and measured by the bench.
    private const int Reads = 1_000;

    // One pack for every test: writing and loading 20,000 defs costs seconds, and the same database serves
    // every one of these tests.
    private ContentReadLoad _content = null!;
    private string _folder = null!;

    [OneTimeSetUp]
    public void WriteThePack()
    {
        _folder = OwnFolder();
        _content = new ContentReadLoad(_folder);
    }

    [OneTimeTearDown]
    public void RemoveThePack()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // The shape goal.md states for the scenario: a million reads of a def field by slot (goal.md,
    // *Performance*). A tick that read fewer would measure less work than the budget was set for.
    [Test]
    public void ReadsPerTick_TheLoadsShape_IsAMillionReadsOfADefFieldBySlot()
    {
        Assert.That(DefsLookupLoad.ReadsPerTick, Is.EqualTo(1_000_000));
    }

    // The database the tick reads is the one content-read's whole pack leaves behind: a load that faulted or
    // built none throws rather than letting a tick measure a smaller store than the budget was set on.
    [Test]
    public void Defs_TheLoadReadsFrom_AreTheContentReadPacksTwentyThousand()
    {
        var load = new DefsLookupLoad(_content, Reads);

        Assert.That(load.Defs, Is.EqualTo(ContentReadLoad.Defs));
    }

    [Test]
    public void RunTick_OneTick_ReadsADefFieldOnceForEveryReadOfTheTick()
    {
        var load = new DefsLookupLoad(_content, Reads);

        load.RunTick(tick: 0);

        Assert.Multiple(() =>
        {
            Assert.That(load.Reads, Is.EqualTo(Reads));
            Assert.That(load.Accumulated, Is.Not.Zero, "the fold of the fields the tick read");
        });
    }

    [Test]
    public void RunTick_ASecondTick_CountsItsOwnReadsAndFoldsItsOwnTickNumber()
    {
        var load = new DefsLookupLoad(_content, Reads);

        load.RunTick(tick: 0);
        var afterTheFirst = load.Accumulated;
        load.RunTick(tick: 1);

        Assert.Multiple(() =>
        {
            Assert.That(load.Reads, Is.EqualTo(2 * Reads));

            // A tick that was skipped, or one whose number did not reach the fold, reads as the first tick
            // twice over.
            Assert.That(load.Accumulated, Is.Not.EqualTo(2 * afterTheFirst));
        });
    }

    [Test]
    public void Reads_BeforeAnyTick_IsNone()
    {
        var load = new DefsLookupLoad(_content, Reads);

        Assert.Multiple(() =>
        {
            Assert.That(load.Reads, Is.Zero);
            Assert.That(load.Accumulated, Is.Zero);
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoReads_ThrowsNamingTheReadsATickDoes(int reads)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new DefsLookupLoad(_content, reads));

        Assert.That(thrown.ParamName, Is.EqualTo("readsPerTick"));
    }

    // The read runs inside a tick, where a collection is a hitch (design section 9), so the scenario's own
    // tick allocates nothing at the size the bench measures it at - the bench's own zero-byte rule judges
    // the pass, and this says so without a Release run.
    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new DefsLookupLoad(_content, DefsLookupLoad.ReadsPerTick);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(warmUpRuns: 1, measuredRuns: 2, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The fold of all three ticks: proof the measured reads really ran and were not elided.
        Assert.That(load.Accumulated, Is.Not.Zero);
    }

    // The report line a reader of a pass sees: how many reads the pass really did, and the fold that says
    // nothing in the loop was dropped.
    [Test]
    public void Produced_AfterATick_SaysHowManyReadsThePassDidAndWhatTheyFoldedTo()
    {
        var load = new DefsLookupLoad(_content, Reads);

        load.RunTick(tick: 0);

        Assert.That(load.Produced, Is.EqualTo(
            FormattableString.Invariant($"{Reads} fields read, fold 0x{load.Accumulated:X16}")));
    }

    // A folder of this load's own under the fixture's prefix, so the measurement's own pack on this machine
    // is never written over (ContentReadLoad).
    private static string OwnFolder() =>
        Path.Combine(Path.GetTempPath(), $"economicon-bench-content-read-defs-lookup-{Guid.NewGuid():N}");
}
