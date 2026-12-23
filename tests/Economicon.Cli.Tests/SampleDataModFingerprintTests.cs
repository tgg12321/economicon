// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The fingerprint of the base pack under the sample data mod: a mod that brings no code still changes what
/// the sim runs on, so it has to change the fingerprint, and the content it produced has to fingerprint as
/// itself after a trip through the writer (work/m3-fingerprint/goal.md). This lives in a file of its own
/// because only a test named after that pack may name it (SamplePackNamesTests).
/// </summary>
public class SampleDataModFingerprintTests
{
    private static readonly string[] TheBasePackThenTheMod = ["sample", "sample.mod"];

    /// <summary>
    /// What a host running these packs in process registered: the stand-in mod's own modules, so the module
    /// list part of the fingerprint is not empty and a comparison that names the content hash had to pass
    /// the other two parts to get there.
    /// </summary>
    private static readonly FingerprintedModule[] TheModulesAHostRegistered =
    [
        Fingerprinted(new FloorModule()),
        Fingerprinted(new StockroomModule()),
    ];

    /// <summary>The engine's own numbers for a world, which the base pack writes and the mod patches.</summary>
    private const string TheWorld = "sample:world";

    /// <summary>The chunk size the mod patches into the world def, as its own file writes it.</summary>
    private const string ThePatchedChunkSize = "\"chunkSize\": 128";

    /// <summary>What a copy of the mod patches instead, to show that one world setting moves the number.</summary>
    private const string AWiderChunkSize = "\"chunkSize\": 256";

    [Test]
    public void Of_TheBasePackUnderTheDataMod_ChangesTheValueAndListsBothPacks()
    {
        var defTypes = Registered();

        var alone = Fingerprint([BasePack.Folder], defTypes, []);
        var modded = Fingerprint([BasePack.Folder, SampleDataModValidateTests.Folder], defTypes, []);

        Assert.Multiple(() =>
        {
            Assert.That(modded.Value, Is.Not.EqualTo(alone.Value));
            Assert.That(
                modded.Packs.Select(pack => pack.Id).ToArray(), Is.EqualTo(TheBasePackThenTheMod));
            Assert.That(
                alone.ReasonItDiffersFrom(modded),
                Is.EqualTo(
                    "the pack list differs: pack 'sample.mod' missing here and pack 'sample.mod' 1.0.0 in the other fingerprint."));
        });
    }

    [Test]
    public void ContentFingerprint_TheBasePackUnderTheDataModWrittenBackOutAndLoadedAgain_IsTheSame()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var defTypes = Registered();

        var before = Fingerprint([BasePack.Folder, SampleDataModValidateTests.Folder], defTypes, [], into);
        var after = Fingerprint(
            [.. TheBasePackThenTheMod.Select(pack => Path.Combine(into, pack))], defTypes, []);

        Assert.Multiple(() =>
        {
            Assert.That(before.ReasonItDiffersFrom(after), Is.Null);
            Assert.That(after.Value, Is.EqualTo(before.Value));
        });
    }

    // The bug this catches: a fingerprint taken over what a pack's files wrote rather than over what the
    // database resolved. Two setups whose only difference is a mod's patch of a world setting would then
    // carry the same number while their sims ran on different chunk sizes, which is the one thing this
    // number exists to catch.
    [Test]
    public void Of_TheModPatchingAWorldSettingToAnotherValue_ChangesTheValueAndNamesTheContentHash()
    {
        using var folder = PackFolder.Create();
        var defTypes = Registered();
        var wider = CopyOfTheMod(folder.PathOf("wider"), ThePatchedChunkSize, AWiderChunkSize);

        var patched = Fingerprint(
            [BasePack.Folder, SampleDataModValidateTests.Folder], defTypes, TheModulesAHostRegistered);
        var widened = Fingerprint([BasePack.Folder, wider], defTypes, TheModulesAHostRegistered);

        Assert.Multiple(() =>
        {
            Assert.That(widened.Value, Is.Not.EqualTo(patched.Value));
            Assert.That(widened.Packs, Is.EqualTo(patched.Packs), "the same two packs at the same versions");
            Assert.That(widened.Modules, Is.EqualTo(patched.Modules), "the same modules");
            Assert.That(
                patched.ReasonItDiffersFrom(widened),
                Is.EqualTo(FormattableString.Invariant(
                    $"the content hash differs: 0x{patched.ContentHash:X16} here and 0x{widened.ContentHash:X16} in the other fingerprint.")));
        });
    }

    // What makes the test above a test of the patched setting and not of the copying: the same bytes in
    // another folder fingerprint as the mod itself, so the only difference left between the two runs is the
    // one number the copy changed. It also pins that where a pack lies on disk stays out of the number.
    [Test]
    public void Of_TheDataModCopiedWordForWordToAnotherFolder_IsTheSameFingerprint()
    {
        using var folder = PackFolder.Create();
        var defTypes = Registered();
        var copied = CopyOfTheMod(folder.PathOf("copied"));

        var mod = Fingerprint(
            [BasePack.Folder, SampleDataModValidateTests.Folder], defTypes, TheModulesAHostRegistered);
        var copy = Fingerprint([BasePack.Folder, copied], defTypes, TheModulesAHostRegistered);

        Assert.Multiple(() =>
        {
            Assert.That(copy.ReasonItDiffersFrom(mod), Is.Null);
            Assert.That(copy.Value, Is.EqualTo(mod.Value));
        });
    }

    // The bug this catches: a writer that puts the base pack's own line back out, so the written folders
    // load as the unpatched world. They would fingerprint as something else, and a replay made from them
    // would run on the chunk size the mod was there to change.
    [Test]
    public void WriteTo_TheBasePackUnderTheDataModLoadedAgain_HoldsTheWorldSettingTheModPatchedIn()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var defTypes = Registered();
        Fingerprint(
            [BasePack.Folder, SampleDataModValidateTests.Folder], defTypes, TheModulesAHostRegistered, into);

        var again = FieldOf(
            [.. TheBasePackThenTheMod.Select(pack => Path.Combine(into, pack))],
            defTypes,
            TheWorld,
            "chunkSize");

        Assert.That(again, Is.EqualTo("128"));
    }

    /// <summary>
    /// The fingerprint of what <paramref name="sources"/> load as, run by a host that registered
    /// <paramref name="modules"/>, and the canonical form written to <paramref name="writeTo"/> when one is
    /// given.
    /// </summary>
    private static ContentFingerprint Fingerprint(
        string[] sources,
        DefTypeRegistry defTypes,
        FingerprintedModule[] modules,
        string? writeTo = null)
    {
        using var packs = Opened(sources);
        var load = Loaded(packs, defTypes);
        if (writeTo is not null)
        {
            CanonicalContent.Of(load, packs, defTypes).WriteTo(writeTo);
        }

        var fingerprint = ContentFingerprint.Of(load, packs, defTypes, modules, []);
        TestContext.Out.WriteLine(
            $"{fingerprint} over {string.Join(", ", fingerprint.Packs.Select(pack => pack.Id))}");
        return fingerprint;
    }

    /// <summary>What the content under <paramref name="sources"/> holds for one field of one def.</summary>
    private static string FieldOf(
        string[] sources, DefTypeRegistry defTypes, string id, string field)
    {
        using var packs = Opened(sources);
        var def = Loaded(packs, defTypes).Defs.Single(
            candidate => string.Equals(candidate.Id.ToString(), id, StringComparison.Ordinal));
        return DefPrinter.FieldsOf(def, defTypes).Single(
            printed => string.Equals(printed.Path, field, StringComparison.Ordinal)).Value;
    }

    /// <summary>
    /// The mod's own files under <paramref name="into"/>, with <paramref name="replacing"/> written as
    /// <paramref name="with"/> wherever it appears. The manifest is copied word for word, so the copy is the
    /// same pack at the same version and nothing but the replaced text can move the fingerprint.
    /// </summary>
    private static string CopyOfTheMod(string into, string replacing = "", string with = "")
    {
        var from = SampleDataModValidateTests.Folder;
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        var replaced = 0;
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            if (replacing.Length > 0 && text.Contains(replacing, StringComparison.Ordinal))
            {
                replaced++;
                text = text.Replace(replacing, with, StringComparison.Ordinal);
            }

            var to = Path.Combine(into, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.WriteAllText(to, text, utf8);
        }

        Assert.That(
            replaced,
            Is.EqualTo(replacing.Length > 0 ? 1 : 0),
            $"the mod's files should hold '{replacing}' exactly once");
        return into;
    }

    private static PackSet Opened(string[] sources)
    {
        var packs = PackSet.Open([.. sources]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        return packs;
    }

    private static ContentLoad Loaded(PackSet packs, DefTypeRegistry defTypes)
    {
        var load = ContentLoad.Of(packs, defTypes, ModuleRuleValues.Of(new SampleModule(), new EngineDefsModule()));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return load;
    }

    private static FingerprintedModule Fingerprinted(IModule module) => new(module.Id, module.Version);

    private static DefTypeRegistry Registered()
    {
        var registry = ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule());
        return registry;
    }
}
