// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The canonical form: a loaded content database written back out as def files. The same loaded content gives
/// the same bytes wherever and however it is written, which is what the content fingerprint is taken over
/// (docs/formats/canonical-def-files.md).
/// </summary>
// The working-directory test moves the process's current directory, which every test in the run shares.
[NonParallelizable]
public class CanonicalContentTests
{
    private static readonly string[] TheSampleBasePacksFiles = ["sample/pack.json", "sample/defs/defs.json"];

    private const string AManifestOfTheEdgePack = """
        { "id": "edge", "version": "1.0.0", "gameVersions": "(,)" }
        """;

    private const string AManifestOfTheEdgePackCarryingCode = """
        {
          "id": "edge", "version": "1.0.0", "gameVersions": "(,)",
          "carriesCode": true,
          "assemblies": [
            { "path": "bin/Edge.dll", "runs": "simulation" },
            { "path": "bin/Edge.Ui.dll", "runs": "presentation" }
          ]
        }
        """;

    /// <summary>
    /// Two defs holding every kind of value at an edge: zero, a negative, the largest whole number a long
    /// holds, the smallest step a <see cref="Fixed64"/> holds, an empty string, and a string holding each
    /// character JSON must escape beside ones it must not.
    /// </summary>
    private const string TheEdgeDefs = """
        [
          {
            "type": "sample:thing", "id": "edge:first",
            "count": 0, "rate": 0, "enabled": false,
            "label": "a quote \" a backslash \\ a tab \t a line end \n a less-than < and caf\u00e9",
            "needs": "edge:second", "steps": [], "part": { "weight": 0.0000000002, "limit": 9223372036854775807 }
          },
          {
            "type": "sample:thing", "id": "edge:second",
            "count": -9223372036854775808, "rate": -0.5, "enabled": true, "label": "",
            "needs": "edge:first", "steps": [-1, 0, 1], "part": { "weight": 2, "limit": -1 }
          }
        ]
        """;

    private const string TheEdgePacksCanonicalForm = """
        --- edge/pack.json ---
        {
          "id": "edge",
          "version": "1.0.0",
          "gameVersions": "(,)"
        }
        --- edge/defs/defs.json ---
        [
          {
            "type": "sample:thing",
            "id": "edge:first",
            "count": 0,
            "rate": 0,
            "enabled": false,
            "label": "a quote \" a backslash \\ a tab \t a line end \n a less-than < and café",
            "needs": "edge:second",
            "steps": [],
            "part": {
              "weight": 0.0000000002,
              "limit": 9223372036854775807
            }
          },
          {
            "type": "sample:thing",
            "id": "edge:second",
            "count": -9223372036854775808,
            "rate": -0.5,
            "enabled": true,
            "label": "",
            "needs": "edge:first",
            "steps": [
              -1,
              0,
              1
            ],
            "part": {
              "weight": 2,
              "limit": -1
            }
          }
        ]
        """ + "\n";

    [Test]
    public void Of_TheSampleBasePack_WritesAFolderPerPackOfTheLoad()
    {
        var written = CanonicalOfTheSampleBasePack();

        Assert.That(written.Files.Select(file => file.Path), Is.EqualTo(TheSampleBasePacksFiles));
    }

    // The canonical form is what a save's fingerprint is taken over, so a pack whose assemblies the form left
    // out would fingerprint the same as the same pack carrying no code at all - two different runs under one
    // name. Read back here rather than pinned as text, because what has to survive is the manifest.
    [Test]
    public void Of_APackNamingTheAssembliesItCarries_WritesAManifestThatReadsBackToTheSameAssemblies()
    {
        using var folder = TestFolder.Create();
        folder.Write($"edge/{PackManifest.FileName}", AManifestOfTheEdgePackCarryingCode);
        folder.Write("edge/bin/Edge.dll", "not really an assembly, but a file the pack holds");
        folder.Write("edge/bin/Edge.Ui.dll", "not really an assembly, but a file the pack holds");
        folder.Write("edge/defs/edge.json", TheEdgeDefs);
        var registry = Things.Registered();
        using var packs = PackSet.Open([folder.PathOf("edge")]);
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));

        var written = CanonicalContent.Of(load, packs, registry);

        var manifest = written.Files.Single(file =>
            string.Equals(file.Path, $"edge/{PackManifest.FileName}", StringComparison.Ordinal)).Text;
        var read = PackManifest.Read("edge", Encoding.UTF8.GetBytes(manifest));
        Assert.That(read.Error, Is.Null, read.Error?.ToString());
        Assert.That(read.Manifest!.CarriesCode, Is.True);
        Assert.That(
            read.Manifest.Assemblies.Select(each => (each.Path, each.Runs)),
            Is.EqualTo(new[]
            {
                ("bin/Edge.dll", PackAssemblyRuns.Simulation),
                ("bin/Edge.Ui.dll", PackAssemblyRuns.Presentation),
            }));
    }

    [Test]
    public void Of_TheSampleBasePack_IsTheTextOfTheGoldenFile() =>
        Golden.Verify(WrittenForm.TextOf(CanonicalOfTheSampleBasePack()), "CanonicalContent.SampleBasePack");

    // A field order, a number or a name that came from a dictionary, a hash or a thread would differ between
    // two loads in the same process, and the fingerprint of a save would differ from the fingerprint of the
    // same content loaded again.
    [Test]
    public void WriteTo_TwiceInOneProcess_IsByteIdenticalFiles()
    {
        using var once = TestFolder.Create();
        using var again = TestFolder.Create();

        CanonicalOfTheSampleBasePack().WriteTo(once.Path);
        CanonicalOfTheSampleBasePack().WriteTo(again.Path);

        Assert.That(WrittenForm.BytesOf(again.Path), Is.EqualTo(WrittenForm.BytesOf(once.Path)));
    }

    // A path written relative to where the process happens to be running, or a load that reads files in the
    // order the file system gives from there, would change the bytes with the working directory.
    [Test]
    public void WriteTo_FromAnotherWorkingDirectory_IsByteIdenticalFiles()
    {
        using var here = TestFolder.Create();
        using var elsewhere = TestFolder.Create();
        using var somewhereElseToRunFrom = TestFolder.Create();
        CanonicalOfTheSampleBasePack().WriteTo(here.Path);
        var was = Environment.CurrentDirectory;

        try
        {
            Environment.CurrentDirectory = somewhereElseToRunFrom.Path;
            CanonicalOfTheSampleBasePack().WriteTo(elsewhere.Path);
        }
        finally
        {
            Environment.CurrentDirectory = was;
        }

        Assert.That(WrittenForm.BytesOf(elsewhere.Path), Is.EqualTo(WrittenForm.BytesOf(here.Path)));
    }

    // A number written through the current culture would write a comma for the decimal point on the owner's
    // machine in one country and a point in another, and the two would hash differently.
    [Test]
    public void Of_UnderACultureThatWritesADecimalComma_IsTheTextOfTheGoldenFile()
    {
        using var culture = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());

        Golden.Verify(WrittenForm.TextOf(CanonicalOfTheSampleBasePack()), "CanonicalContent.SampleBasePack");
    }

    // The exact text of a number and of a string is what the fingerprint is taken over, so each kind of
    // value is pinned here rather than left to whatever a writer happens to do: a whole number in ASCII
    // digits, a Fixed64 as the shortest decimal that reads back as itself, and a string escaped only where
    // JSON must.
    [Test]
    public void Of_ValuesAtTheEdgeOfTheirKind_WritesTheTextTheFormStates()
    {
        using var folder = TestFolder.Create();
        folder.Write($"edge/{PackManifest.FileName}", AManifestOfTheEdgePack);
        folder.Write("edge/defs/edge.json", TheEdgeDefs);
        var registry = Things.Registered();
        using var packs = PackSet.Open([folder.PathOf("edge")]);
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));

        var written = CanonicalContent.Of(load, packs, registry);

        Assert.That(WrittenForm.TextOf(written), Is.EqualTo(TheEdgePacksCanonicalForm));
    }

    // What the form says a string is cannot depend on how long that string happens to be: were a long value
    // escaped by another route than a short one, two packs holding the same text would write it two ways and
    // so fingerprint apart.
    [Test]
    public void Of_ATextValueFarLongerThanAnyOther_WritesTheSameEscapesAsAShortOne()
    {
        var mostlyPlain = new string('a', 2_000);
        var asItsFileWritesIt = $"{mostlyPlain} a quote \\\" a backslash \\\\ and caf\\u00e9";
        var asTheFormWritesIt = $"{mostlyPlain} a quote \\\" a backslash \\\\ and café";
        using var folder = TestFolder.Create();
        folder.Write($"edge/{PackManifest.FileName}", AManifestOfTheEdgePack);
        folder.Write("edge/defs/edge.json", $$"""
            [
              {
                "type": "sample:thing", "id": "edge:long",
                "count": 0, "rate": 0, "enabled": false, "label": "{{asItsFileWritesIt}}",
                "needs": "edge:long", "steps": [], "part": { "weight": 0, "limit": 0 }
              }
            ]
            """);
        var registry = Things.Registered();
        using var packs = PackSet.Open([folder.PathOf("edge")]);
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));

        var written = CanonicalContent.Of(load, packs, registry);

        Assert.That(WrittenForm.TextOf(written), Does.Contain($"\"label\": \"{asTheFormWritesIt}\""));
    }

    // The writer and the registry each hold their own list of the field kinds a def file can carry. Were the
    // writer's list left to a catch-all arm, a kind nobody taught it to write would come out as whatever that
    // arm happened to do - an object with no fields - and the fingerprint would quietly cover a def the
    // loader cannot read back.
    [Test]
    public void ReasonItCannotBeWritten_AFieldOfAKindTheWriterHasNoFormFor_NamesTheDefTypeTheFieldAndTheKind()
    {
        var reason = CanonicalContent.ReasonItCannotBeWritten(
            new NamespacedId("test:bag"), typeof(Unbindable.BagDef), Reading());

        Assert.That(reason, Does.Contain("test:bag").And.Contain("'bag'").And.Contain("unsupported"));
    }

    [Test]
    public void ReasonItCannotBeWritten_AFieldOfANestedRecordTheWriterHasNoFormFor_NamesThePathOfThatField()
    {
        var reason = CanonicalContent.ReasonItCannotBeWritten(
            new NamespacedId("test:holder"), typeof(Unbindable.HolderDef), Reading());

        Assert.That(reason, Does.Contain("'part.count'"));
    }

    [Test]
    public void ReasonItCannotBeWritten_ADefTypeTheSamplePacksUse_IsNothing()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        var options = registry.Reading();

        Assert.That(
            registry.DefTypes.Select(
                defType => CanonicalContent.ReasonItCannotBeWritten(
                    defType.TypeId, defType.Record, options)),
            Is.All.Null);
    }

    /// <summary>How the unloadable records are read: their own metadata, which the registry refuses.</summary>
    private static JsonSerializerOptions Reading() => DefTypeRegistry.ReadWith(UnbindableDefs.Default);

    private static CanonicalContent CanonicalOfTheSampleBasePack()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var packs = PackSet.Open([BasePack.Folder]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return CanonicalContent.Of(load, packs, registry);
    }
}
