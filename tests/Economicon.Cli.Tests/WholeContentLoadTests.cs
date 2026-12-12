// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The load `engine:content-load` measures: `content-read`'s pack read, its defs bound, every reference of
/// theirs resolved and the database built, and the counts a pass of it leaves behind.
/// </summary>
// Writing and loading a pack of 20,000 defs is well past a fast test's 1 s budget, as content-read's own
// tests are (.claude/rules/tests.md).
[Category("Slow")]
public class WholeContentLoadTests
{
    // One pack for every test: writing it costs seconds and no test here changes it. The fault test writes
    // over a def file of its own folder, so it keeps a pack to itself.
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
        Remove(_folder);
    }

    // What the scenario is defined as: content-read's whole pack, bound, with every one of its references
    // resolved (goal.md, *Performance*). A tick that bound fewer defs, or resolved fewer references than the
    // pack writes, would measure less work than the budget was set for.
    [Test]
    public void RunTick_OneTick_BindsEveryDefOfThePackAndResolvesEveryReferenceOfThem()
    {
        var load = new WholeContentLoad(_content);

        load.RunTick();

        Assert.Multiple(() =>
        {
            Assert.That(load.DefsBound, Is.EqualTo(ContentReadLoad.Defs));
            Assert.That(
                load.ReferencesResolved,
                Is.EqualTo((long)ContentReadLoad.Defs * ContentReadLoad.ReferencesPerDef));
        });
    }

    [Test]
    public void RunTick_ASecondTick_CountsItsOwnDefsAndItsOwnReferences()
    {
        var load = new WholeContentLoad(_content);

        load.RunTick();
        load.RunTick();

        Assert.Multiple(() =>
        {
            Assert.That(load.DefsBound, Is.EqualTo(2L * ContentReadLoad.Defs));
            Assert.That(
                load.ReferencesResolved,
                Is.EqualTo(2L * ContentReadLoad.Defs * ContentReadLoad.ReferencesPerDef));
        });
    }

    [Test]
    public void DefsBound_BeforeAnyTick_IsNone()
    {
        var load = new WholeContentLoad(_content);

        Assert.Multiple(() =>
        {
            Assert.That(load.DefsBound, Is.Zero);
            Assert.That(load.ReferencesResolved, Is.Zero);
        });
    }

    // The report line a reader of a pass sees: the defs its ticks bound and the references they resolved,
    // which is what says the ticks really ran (plan.json, T5).
    [Test]
    public void Produced_AfterATick_SaysHowManyDefsItBoundAndHowManyReferencesItResolved()
    {
        var load = new WholeContentLoad(_content);

        load.RunTick();

        Assert.That(load.Produced, Is.EqualTo("20000 defs bound, 40000 references resolved"));
    }

    // A pack that does not load is a fault path, which costs nothing like the work the budget was set on: a
    // tick throws rather than reporting a number of it (plan.json, T5).
    [Test]
    public void RunTick_APackWhoseDefsDoNotLoad_ThrowsNamingTheFolderAndTheFirstFault()
    {
        var folder = OwnFolder();
        try
        {
            var load = new WholeContentLoad(new ContentReadLoad(folder));
            File.WriteAllText(Path.Combine(folder, "defs", "thing.json"), "this is not a def file");

            var thrown = Assert.Throws<InvalidOperationException>(load.RunTick);

            Assert.Multiple(() =>
            {
                Assert.That(thrown.Message, Does.Contain(folder));
                Assert.That(load.DefsBound, Is.Zero, "a fault path is not a measurement");
            });
        }
        finally
        {
            Remove(folder);
        }
    }

    // A folder of this load's own under the fixture's prefix, so the measurement's own pack on this machine
    // is never written over (ContentReadLoad).
    private static string OwnFolder() =>
        Path.Combine(Path.GetTempPath(), $"economicon-bench-content-read-whole-{Guid.NewGuid():N}");

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
