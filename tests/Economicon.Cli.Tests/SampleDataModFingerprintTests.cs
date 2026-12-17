// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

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

    [Test]
    public void Of_TheBasePackUnderTheDataMod_ChangesTheValueAndListsBothPacks()
    {
        var defTypes = Registered();

        var alone = Fingerprint([BasePack.Folder], defTypes);
        var modded = Fingerprint([BasePack.Folder, SampleDataModValidateTests.Folder], defTypes);

        Assert.Multiple(() =>
        {
            Assert.That(modded.Value, Is.Not.EqualTo(alone.Value));
            Assert.That(
                modded.Packs.Select(pack => pack.Id).ToArray(), Is.EqualTo(TheBasePackThenTheMod));
            Assert.That(
                alone.ReasonItDiffersFrom(modded),
                Is.EqualTo("the pack list differs: 1 packs here and 2 in the other fingerprint."));
        });
    }

    [Test]
    public void ContentFingerprint_TheBasePackUnderTheDataModWrittenBackOutAndLoadedAgain_IsTheSame()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var defTypes = Registered();

        var before = Fingerprint([BasePack.Folder, SampleDataModValidateTests.Folder], defTypes, into);
        var after = Fingerprint(
            [.. TheBasePackThenTheMod.Select(pack => Path.Combine(into, pack))], defTypes);

        Assert.Multiple(() =>
        {
            Assert.That(before.ReasonItDiffersFrom(after), Is.Null);
            Assert.That(after.Value, Is.EqualTo(before.Value));
        });
    }

    /// <summary>
    /// The fingerprint of what <paramref name="sources"/> load as, with no modules because this is a mod
    /// that brings none, and the canonical form written to <paramref name="writeTo"/> when one is given.
    /// </summary>
    private static ContentFingerprint Fingerprint(
        string[] sources, DefTypeRegistry defTypes, string? writeTo = null)
    {
        using var packs = PackSet.Open([.. sources]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        if (writeTo is not null)
        {
            CanonicalContent.Of(load, packs, defTypes).WriteTo(writeTo);
        }

        var fingerprint = ContentFingerprint.Of(load, packs, defTypes, []);
        TestContext.Out.WriteLine(
            $"{fingerprint} over {string.Join(", ", fingerprint.Packs.Select(pack => pack.Id))}");
        return fingerprint;
    }

    private static DefTypeRegistry Registered()
    {
        var registry = ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule());
        return registry;
    }
}
