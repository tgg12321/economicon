// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Sim;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// The code part where it is produced: a load's own packs, hashed, folded into the fingerprint a save, a
/// replay or a joining peer compares. The parts of the comparison itself are tested from parts alone
/// (Economicon.Sim.Tests.ContentFingerprintPartsTests); what is tested here is that a real load fills them.
/// </summary>
[TestFixture]
public sealed class CodeFingerprintTests
{
    // The whole point of the part: two loads that agree on every pack, version, module and def, and differ
    // only in which build of one mod they carry, are two different fingerprints.
    [Test]
    public void Of_TwoLoadsOfOnePackRebuiltUnderTheSameVersion_AreDifferentFingerprints()
    {
        // One pack ID under two folders: the two agree on every pack, version, module and def, as a player's
        // own folder does before and after he updates the mod in it.
        using var before = TestFolder.Create();
        using var after = TestFolder.Create();
        var built = FingerprintOf(RebuiltCodePackAt(before, "rebuilt.mod", "one"));
        var rebuilt = FingerprintOf(RebuiltCodePackAt(after, "rebuilt.mod", "two"));

        var difference = built.FirstDifferenceFrom(rebuilt);

        Assert.Multiple(() =>
        {
            Assert.That(rebuilt.Value, Is.Not.EqualTo(built.Value));
            Assert.That(difference?.Part, Is.EqualTo(ContentDifference.ThePackCode));
            Assert.That(difference?.Expected, Does.Contain($"pack 'rebuilt.mod' file '{FileOf(Rebuilt)}'"));
            Assert.That(built.Packs, Is.EqualTo(rebuilt.Packs), "the pack lists are the same");
            Assert.That(built.ContentHash, Is.EqualTo(rebuilt.ContentHash), "the defs are the same");
            Assert.That(built.Code.Single().Hash, Is.Not.EqualTo(rebuilt.Code.Single().Hash));
        });
    }

    // Read back as its parts - out of a save, off a peer's claim - the number is folded again from those
    // parts and comes out the same, so nothing of the code part is taken on trust from the sender.
    [Test]
    public void Of_TheCodePartOfALoadRebuiltFromItsPartsAlone_IsTheSameNumber()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "only", Lockstep);

        var loaded = FingerprintOf(only);
        var fromItsParts = ContentFingerprint.Of(
            loaded.Packs, loaded.Modules, loaded.Code, loaded.ContentHash);

        Assert.Multiple(() =>
        {
            Assert.That(fromItsParts.Value, Is.EqualTo(loaded.Value));
            Assert.That(loaded.Code.Single().Path, Is.EqualTo(FileOf(Lockstep)));
            Assert.That(loaded.Code.Single().PackId, Is.EqualTo("only"));
        });
    }

    // A pack carrying no code leaves the part empty, so its number is the number a load of it took before
    // the part existed (goal.md, *Nothing moves without code mods*).
    [Test]
    public void Of_ALoadOfAPackCarryingNoCode_HasAnEmptyCodePart()
    {
        using var folder = TestFolder.Create();
        var plain = ContentPackAt(folder, "plain");

        var loaded = FingerprintOf(plain);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Code, Is.Empty);
            Assert.That(loaded.WithItsParts(), Does.Not.Contain("code:"));
        });
    }

    /// <summary>
    /// And the fingerprint of a pack with both halves is the same whether the host draws or not. Presentation
    /// code takes no part in a simulation, so hashing it would leave a game window and a headless run of the
    /// same packs with two fingerprints: a save made in the window would refuse to load in econ, and two
    /// players could not share a session because one of them drew it (goal.md, *Fingerprints differ*).
    /// </summary>
    [Test]
    public void Fingerprinted_OfAPackWhosePresentationHalfAHostThatDrawsLoaded_IsWhatAHeadlessRunHashes()
    {
        using var folder = TestFolder.Create();
        var both = CodePackAt(
            folder,
            "testmod",
            [(Lockstep, PackAssemblyRuns.Simulation), (Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([both]);
        var headless = LoadedCode.Of(packs);
        var drawing = LoadedCode.Of(packs, draws: true);

        Assert.Multiple(() =>
        {
            Assert.That(headless.Ok, Is.True, string.Join("; ", headless.Errors));
            Assert.That(drawing.Ok, Is.True, string.Join("; ", drawing.Errors));
            Assert.That(drawing.Fingerprinted, Is.EqualTo(headless.Fingerprinted));
            Assert.That(
                headless.Fingerprinted.Select(hashed => hashed.Path),
                Is.EqualTo(new[] { FileOf(Lockstep) }));
        });
    }

    // The one call a run makes, over the one load its code came out of: no module is registered, so the def
    // types are empty and the content part is the canonical form of a pack with no defs.
    private static ContentFingerprint FingerprintOf(string pack)
    {
        using var packs = PackSet.Open([pack]);
        var defTypes = ModuleDefTypes.Of();
        var load = ContentLoad.Of(packs, defTypes, ModuleRuleValues.Of());
        var code = LoadedCode.Of(packs);
        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors));
            Assert.That(code.Ok, Is.True, string.Join("; ", code.Errors));
        });

        return ContentFingerprint.Of(load, packs, defTypes, [], code.Fingerprinted);
    }
}
