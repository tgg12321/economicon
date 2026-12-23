// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The content fingerprint: what content a run was made with, in three parts a save, a replay or a joining
/// client can compare one at a time - the packs with their versions in load order, the modules with their
/// versions, and a hash over the canonical form of every resolved def (work/m3-fingerprint/goal.md).
/// Tested from the host's side rather than beside the value, because a fingerprint is a host's: these tests
/// hand in the packs, the def types and the module list exactly as the engine's own host does
/// (work/m3-fingerprint/questions.md A10).
/// </summary>
public class ContentFingerprintTests
{
    private const string ModDefs = "defs/groups.json";

    /// <summary>What a host hands in: the modules it registered, with the versions they promise.</summary>
    private static readonly FingerprintedModule[] TwoModules =
    [
        new(new NamespacedId("engine:clock"), new ModuleVersion(1, 0, 0)),
        new(new NamespacedId("engine:entities"), new ModuleVersion(2, 1, 0)),
    ];

    /// <summary>The sample pack and the two mods that need it, each with its version, in load order.</summary>
    private static readonly string[] ThePacksInLoadOrder = ["sample 1.0.0", "alpha 1.0.0", "beta 1.0.0"];

    /// <summary>The same two modules whichever order the host hands them in: by ID.</summary>
    private static readonly string[] TheModulesById = ["engine:clock 1.0.0", "engine:entities 2.1.0"];

    [Test]
    public void Of_ASamplePackAndTwoMods_HoldsThePacksInLoadOrderTheModulesAndAContentHash()
    {
        using var folder = PackFolder.Create();

        var fingerprint = Fingerprint(ThePackAndTwoMods(folder));

        Assert.Multiple(() =>
        {
            Assert.That(PacksIn(fingerprint), Is.EqualTo(ThePacksInLoadOrder));
            Assert.That(ModulesIn(fingerprint), Is.EqualTo(TheModulesById));
            Assert.That(fingerprint.ContentHash, Is.Not.Zero);
            Assert.That(fingerprint.Value, Is.Not.Zero);
        });
    }

    // The form a save, a log line or a joining client's message carries: one number, always as wide.
    [Test]
    public void ToString_AFingerprint_IsSixteenHexDigitsAfterAZeroX()
    {
        using var folder = PackFolder.Create();

        var fingerprint = Fingerprint(ThePackAndTwoMods(folder));

        Assert.That(fingerprint.ToString(), Does.Match("^0x[0-9A-F]{16}$"));
    }

    [Test]
    public void Of_TheSameSourcesTwice_GivesTheSameValue()
    {
        using var folder = PackFolder.Create();
        var sources = ThePackAndTwoMods(folder);

        var first = Fingerprint(sources);
        var again = Fingerprint(sources);

        Assert.That(again.Value, Is.EqualTo(first.Value));
    }

    // Where a pack lies is the player's business, not the sim's: the same content in another folder, or on
    // another machine's drive, has to fingerprint the same or no two players could compare.
    [Test]
    public void Of_ThePacksCopiedElsewhereOnDisk_GivesTheSameValue()
    {
        using var folder = PackFolder.Create();
        using var elsewhere = PackFolder.Create();
        var sources = ThePackAndTwoMods(folder);

        var here = Fingerprint(sources);
        var there = Fingerprint([.. sources.Select(
            source => CopyOf(source, elsewhere.PathOf(Path.GetFileName(source))))]);

        Assert.That(there.Value, Is.EqualTo(here.Value));
    }

    // How a pack divides its defs among files, and the order the file system lists them in, is the pack
    // author's business too: the defs that came out of them are what the sim runs on.
    [Test]
    public void Of_TheSameDefsSpreadOverDifferentlyNamedFiles_GivesTheSameValue()
    {
        using var folder = PackFolder.Create();
        var oneFile = folder.Pack(
            "one-file", PackFolder.Manifest("alpha", dependencies: "sample"), (ModDefs, $"[{Group("alpha:group-001")},{Group("alpha:group-002")}]"));
        var twoFiles = folder.Pack(
            "two-files",
            PackFolder.Manifest("alpha", dependencies: "sample"),
            ("defs/later.json", $"[{Group("alpha:group-001")}]"),
            ("defs/earlier.json", $"[{Group("alpha:group-002")}]"));

        var whole = Fingerprint([BasePack.Folder, oneFile]);
        var split = Fingerprint([BasePack.Folder, twoFiles]);

        Assert.That(split.Value, Is.EqualTo(whole.Value));
    }

    // Registration order is the host's own (ModuleOrder sorts it before it registers anything), so the order
    // a host happens to hand its modules in must not reach the fingerprint.
    [Test]
    public void Of_TheModulesHandedInAnotherOrder_GivesTheSameValue()
    {
        using var folder = PackFolder.Create();
        var sources = ThePackAndTwoMods(folder);

        var asGiven = Fingerprint(sources);
        var reversed = Fingerprint(sources, [.. TwoModules.Reverse()]);

        Assert.Multiple(() =>
        {
            Assert.That(reversed.Value, Is.EqualTo(asGiven.Value));
            Assert.That(ModulesIn(reversed), Is.EqualTo(ModulesIn(asGiven)));
        });
    }

    [Test]
    public void ReasonItDiffersFrom_TheSameSourcesAndModules_IsNull()
    {
        using var folder = PackFolder.Create();
        var sources = ThePackAndTwoMods(folder);

        var first = Fingerprint(sources);
        var again = Fingerprint(sources);

        Assert.That(first.ReasonItDiffersFrom(again), Is.Null);
    }

    [Test]
    public void ReasonItDiffersFrom_AModAdded_NamesThePackList()
    {
        using var folder = PackFolder.Create();

        var withoutIt = Fingerprint([BasePack.Folder, Mod(folder, "alpha", "mod-alpha")]);
        var withIt = Fingerprint(ThePackAndTwoMods(folder));

        Assert.Multiple(() =>
        {
            Assert.That(withIt.Value, Is.Not.EqualTo(withoutIt.Value));
            Assert.That(
                withoutIt.ReasonItDiffersFrom(withIt),
                Is.EqualTo(
                    "the pack list differs: pack 'beta' missing here and pack 'beta' 1.0.0 in the other fingerprint."));
        });
    }

    // Two mods that do not need each other load in ID order unless the player says otherwise, and what the
    // later one says wins: the same two packs in the other order are not the same content.
    [Test]
    public void ReasonItDiffersFrom_TwoModsSwappedInLoadOrder_NamesThePackList()
    {
        using var folder = PackFolder.Create();
        var sources = ThePackAndTwoMods(folder);

        var alphaFirst = Fingerprint(sources, TwoModules, ["sample", "alpha", "beta"]);
        var betaFirst = Fingerprint(sources, TwoModules, ["sample", "beta", "alpha"]);

        Assert.Multiple(() =>
        {
            Assert.That(betaFirst.Value, Is.Not.EqualTo(alphaFirst.Value));
            Assert.That(
                alphaFirst.ReasonItDiffersFrom(betaFirst),
                Is.EqualTo(
                    "the pack list differs: pack 'alpha' 1.0.0 at position 2 of 3 here and pack 'beta' 1.0.0 at position 2 of 3 in the other fingerprint."));
        });
    }

    [Test]
    public void ReasonItDiffersFrom_APacksVersionChanged_NamesThePackList()
    {
        using var folder = PackFolder.Create();

        var released = Fingerprint([BasePack.Folder, Mod(folder, "alpha", "mod-alpha")]);
        var patched = Fingerprint([BasePack.Folder, Mod(folder, "alpha", "mod-alpha-patched", version: "1.1.0")]);

        Assert.Multiple(() =>
        {
            Assert.That(patched.Value, Is.Not.EqualTo(released.Value));
            Assert.That(
                released.ReasonItDiffersFrom(patched),
                Is.EqualTo(
                    "the pack list differs: pack 'alpha' 1.0.0 at position 2 of 2 here and pack 'alpha' 1.1.0 at position 2 of 2 in the other fingerprint."));
        });
    }

    [Test]
    public void ReasonItDiffersFrom_AModulesVersionChanged_NamesTheModuleList()
    {
        using var folder = PackFolder.Create();
        var sources = ThePackAndTwoMods(folder);

        var before = Fingerprint(sources);
        var after = Fingerprint(sources, [TwoModules[0], TwoModules[1] with { Version = new ModuleVersion(2, 2, 0) }]);

        Assert.Multiple(() =>
        {
            Assert.That(after.Value, Is.Not.EqualTo(before.Value));
            Assert.That(
                before.ReasonItDiffersFrom(after),
                Is.EqualTo(
                    "the module list differs: module 'engine:entities' version 2.1.0 here and module 'engine:entities' version 2.2.0 in the other fingerprint."));
        });
    }

    // The packs and the modules can agree to the letter and the defs still differ, which is the case the
    // content hash is there for.
    [Test]
    public void ReasonItDiffersFrom_OneFieldOfOneDefChanged_NamesTheContentHash()
    {
        using var folder = PackFolder.Create();

        var labelled = Fingerprint([BasePack.Folder, Mod(folder, "alpha", "mod-alpha")]);
        var relabelled = Fingerprint([BasePack.Folder, Mod(folder, "alpha", "mod-alpha-relabelled", label: "two")]);

        Assert.Multiple(() =>
        {
            Assert.That(relabelled.Value, Is.Not.EqualTo(labelled.Value));
            Assert.That(PacksIn(relabelled), Is.EqualTo(PacksIn(labelled)));
            Assert.That(labelled.ReasonItDiffersFrom(relabelled), Does.Match(
                "^the content hash differs: 0x[0-9A-F]{16} here and 0x[0-9A-F]{16} in the other fingerprint[.]$"));
        });
    }

    private static string[] ThePackAndTwoMods(PackFolder folder) =>
        [BasePack.Folder, Mod(folder, "alpha", "mod-alpha"), Mod(folder, "beta", "mod-beta")];

    /// <summary>A mod in a folder of its own, declaring the one def whose field a test changes.</summary>
    private static string Mod(
        PackFolder folder, string id, string folderName, string version = "1.0.0", string label = "one") =>
        folder.Pack(
            folderName,
            PackFolder.Manifest(id, dependencies: "sample", version: version),
            (ModDefs, $"[{Group($"{id}:group-001", label)}]"));

    /// <summary>One def a mod adds, of the sample pack's list-of-everything type.</summary>
    private static string Group(string id, string label = "one") => $$"""
        {
          "type": "sample:group",
          "id": "{{id}}",
          "members": ["sample:thing-001"],
          "measures": [{ "weight": 0.5, "limit": 1 }],
          "labels": ["{{label}}"],
          "flags": [true],
          "rates": [0.25]
        }
        """;

    private static ContentFingerprint Fingerprint(string[] sources) => Fingerprint(sources, TwoModules);

    private static ContentFingerprint Fingerprint(string[] sources, FingerprintedModule[] modules) =>
        Fingerprint(sources, modules, default);

    private static ContentFingerprint Fingerprint(
        string[] sources, FingerprintedModule[] modules, ImmutableArray<string> playerOrder)
    {
        var defTypes = ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule());
        using var packs = PackSet.Open([.. sources], playerOrder: playerOrder);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        var fingerprint = ContentFingerprint.Of(load, packs, defTypes, modules, []);
        TestContext.Out.WriteLine($"{fingerprint} over {string.Join(", ", PacksIn(fingerprint))}");
        return fingerprint;
    }

    private static string[] PacksIn(ContentFingerprint fingerprint) =>
        [.. fingerprint.Packs.Select(pack => FormattableString.Invariant($"{pack.Id} {pack.Version}"))];

    private static string[] ModulesIn(ContentFingerprint fingerprint) =>
        [.. fingerprint.Modules.Select(module => FormattableString.Invariant($"{module.Id} {module.Version}"))];

    /// <summary>The same pack somewhere else on disk, files and all.</summary>
    private static string CopyOf(string pack, string into)
    {
        foreach (var file in Directory.EnumerateFiles(pack, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(into, Path.GetRelativePath(pack, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return into;
    }
}
