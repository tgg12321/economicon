// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The canonical form: a loaded content database written back out as def files. The same loaded content gives
/// the same bytes wherever and however it is written, which is what the content fingerprint is taken over
/// (docs/formats/canonical-def-files.md).
/// </summary>
public class CanonicalContentTests
{
    private static readonly string[] TheSampleBasePacksFiles = ["sample/pack.json", "sample/defs/defs.json"];

    [Test]
    public void WritesAFolderPerPackOfTheLoad()
    {
        var written = CanonicalOfTheSampleBasePack();

        Assert.That(
            written.Files.Select(file => file.Path),
            Is.EqualTo(TheSampleBasePacksFiles));
    }

    private static CanonicalContent CanonicalOfTheSampleBasePack()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        using var packs = PackSet.Open([BasePack.Folder]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return CanonicalContent.Of(load, packs, registry);
    }
}
