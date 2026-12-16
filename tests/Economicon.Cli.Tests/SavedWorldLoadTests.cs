// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What the save-load scenario reports about its own loads: a load that leaves the world somewhere other
/// than where the save was written has not loaded the save, however fast it was, so the pass says so as a
/// fault and the scenario fails on it (work/m2-saves/goal.md, <c>How it is measured</c>).
/// </summary>
public class SavedWorldLoadTests
{
    private const ulong Saved = 0xA1B2C3D4E5F60718;

    // The fault names both hashes: a reader of the report sees where the load left the world and where the
    // save was written, which is what tells a broken restore from a save written of another world. The bug
    // this catches is a pass that reports the times of a load whose world is not the saved one.
    [Test]
    public void StateHashFaults_ALoadThatLeftTheWorldElsewhere_NamesBothHashes()
    {
        var faults = SavedWorldLoad.StateHashFaults(loadsMeasured: 9, loadsMatched: 8, Saved, loaded: 7);

        Assert.That(faults, Has.Count.EqualTo(1));
        Assert.That(faults[0], Does.Contain("1 of 9 loads"));
        Assert.That(faults[0], Does.Contain("0x0000000000000007"));
        Assert.That(faults[0], Does.Contain("0xA1B2C3D4E5F60718"));
    }

    [Test]
    public void StateHashFaults_EveryLoadAtTheSavesOwnHash_FindsNothingWrong()
    {
        var faults = SavedWorldLoad.StateHashFaults(loadsMeasured: 9, loadsMatched: 9, Saved, loaded: Saved);

        Assert.That(faults, Is.Empty);
    }

    // Nothing measured is not a pass whose loads all matched: a scenario whose ticks never ran, or whose
    // zones were never read, would otherwise report a budget met by no load at all.
    [Test]
    public void StateHashFaults_APassNoTickOfWhichLoadedTheSave_SaysNothingWasTimed()
    {
        var faults = SavedWorldLoad.StateHashFaults(loadsMeasured: 0, loadsMatched: 0, Saved, loaded: 0);

        Assert.That(faults, Has.Count.EqualTo(1));
        Assert.That(faults[0], Does.Contain("no measured tick"));
    }
}
