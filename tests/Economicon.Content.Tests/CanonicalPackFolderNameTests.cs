// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What the canonical writer refuses to write a pack as. A pack ID becomes the name of the folder the pack
/// is written into, and a mod chooses its own ID: the writer only writes a pack whose ID is one plain folder
/// name, so no pack can reach outside the folder it was handed.
/// </summary>
public class CanonicalPackFolderNameTests
{
    private const string AManifestOfThePackCalledDotDot = """
        { "id": "..", "version": "1.0.0", "gameVersions": "(,)" }
        """;

    // The pack ID rule allows '.', so '..' is a pack ID a mod can declare. Written through, its folder is
    // the parent of the folder asked for, and the manifest of a pack already sitting there is overwritten.
    [Test]
    public void WriteTo_APackCalledDotDot_RefusesAndWritesNothingOutsideTheFolderItWasGiven()
    {
        using var folder = TestFolder.Create();
        folder.Write($"dots/{PackManifest.FileName}", AManifestOfThePackCalledDotDot);
        var registry = Things.Registered();
        using var packs = PackSet.Open([folder.PathOf("dots")]);
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        var written = CanonicalContent.Of(load, packs, registry);
        var into = folder.PathOf("out/keep");

        var refused = Assert.Throws<NotSupportedException>(() => written.WriteTo(into));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("'..'"));
            Assert.That(File.Exists(folder.PathOf($"out/{PackManifest.FileName}")), Is.False);
            Assert.That(Directory.Exists(into), Is.False);
        });
    }

    [TestCase("")]
    [TestCase(".")]
    [TestCase("..")]
    [TestCase("a/b")]
    [TestCase("a\\b")]
    [TestCase("c:thing")]
    public void ReasonItIsNotAPackFolderName_AnIdThatIsNotOnePlainFolderName_NamesThePack(string packId) =>
        Assert.That(
            CanonicalContent.ReasonItIsNotAPackFolderName(packId),
            Does.Contain($"'{packId}'").And.Contain("folder name"));

    [TestCase("sample")]
    [TestCase("my-mod_2")]
    [TestCase("a.b")]
    public void ReasonItIsNotAPackFolderName_AnIdThatIsOnePlainFolderName_IsNothing(string packId) =>
        Assert.That(CanonicalContent.ReasonItIsNotAPackFolderName(packId), Is.Null);
}
