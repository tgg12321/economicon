// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A pack's one manifest: who it is, what it works with and what it needs. It is read through the same
/// position-keeping reader every other content file goes through, so every field it declares keeps the line
/// it was written on and a fault can name it.
/// </summary>
public class PackManifestTests
{
    private const string Pack = "testpack";

    private static readonly string[] WholeDependencies = ["base", "other.pack"];

    private static readonly string[] WholeAssemblies = ["bin/Mod.dll", "bin/Mod.Ui.dll"];

    private const string Whole = """
        {
          "id": "tradegame",
          "version": "1.4.2",
          "gameVersions": "[1.0.0,2.0.0)",
          "dependencies": ["base", "other.pack"],
          "carriesCode": true,
          "assemblies": [
            { "path": "bin/Mod.dll", "runs": "simulation" },
            { "path": "bin/Mod.Ui.dll", "runs": "presentation" }
          ]
        }
        """;

    [Test]
    public void Read_AWholeManifest_GivesEveryFieldItDeclares()
    {
        var manifest = Readable(Whole);

        Assert.That(manifest.Id, Is.EqualTo("tradegame"));
        Assert.That(manifest.Version, Is.EqualTo(new PackVersion(1, 4, 2)));
        Assert.That(manifest.GameVersions.ToString(), Is.EqualTo("[1.0.0,2.0.0)"));
        Assert.That(manifest.Dependencies.Select(each => each.Id), Is.EqualTo(WholeDependencies));
        Assert.That(manifest.CarriesCode, Is.True);
        Assert.That(manifest.Assemblies.Select(each => each.Path), Is.EqualTo(WholeAssemblies));
    }

    [Test]
    public void Read_OnlyTheRequiredFields_LeavesTheRestAtTheirDefaults()
    {
        var manifest = Readable("""{ "id": "a", "version": "0.1.0", "gameVersions": "(,)" }""");

        Assert.That(manifest.Dependencies, Is.Empty);
        Assert.That(manifest.CarriesCode, Is.False);
        Assert.That(manifest.Assemblies, Is.Empty);
    }

    [Test]
    public void Read_AManifest_NamesThePackAndTheManifestFileInEveryFieldsPlace()
    {
        var manifest = Readable(Whole);

        Assert.That(manifest.Where.Pack, Is.EqualTo(Pack));
        Assert.That(manifest.Where.Path, Is.EqualTo(PackManifest.FileName));
        Assert.That(manifest.IdWhere.Path, Is.EqualTo(PackManifest.FileName));
    }

    // The load-order faults name the manifest line of the entry concerned, so each field keeps its own line.
    [Test]
    public void Read_AWholeManifest_GivesEachFieldTheLineItWasWrittenOn()
    {
        var manifest = Readable(Whole);

        Assert.That(manifest.IdWhere.Line, Is.EqualTo(2));
        Assert.That(manifest.GameVersionsWhere.Line, Is.EqualTo(4));
        Assert.That(manifest.Dependencies[0].Where.Line, Is.EqualTo(5));
        Assert.That(manifest.Dependencies[1].Where.Line, Is.EqualTo(5));
        Assert.That(manifest.Assemblies[0].Where.Line, Is.EqualTo(8));
        Assert.That(manifest.Assemblies[1].Where.Line, Is.EqualTo(9));
    }

    [Test]
    public void Read_DependenciesOneToALine_GivesEachItsOwnLine()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [
                "first",
                "second"
              ]
            }
            """);

        Assert.That(manifest.Dependencies[0].Where.Line, Is.EqualTo(4));
        Assert.That(manifest.Dependencies[1].Where.Line, Is.EqualTo(5));
    }

    [Test]
    public void ReadFrom_AFolderPackWithAManifest_ReadsIt()
    {
        using var folder = TestFolder.Create();
        folder.Write(PackManifest.FileName, Whole);
        folder.Write("bin/Mod.dll", "not really an assembly, but a file the pack holds");
        folder.Write("bin/Mod.Ui.dll", "not really an assembly, but a file the pack holds");
        var pack = FolderPack.Open(Pack, folder.Path).Pack!;

        var read = PackManifest.ReadFrom(pack);

        Assert.That(read.Error, Is.Null);
        Assert.That(read.Manifest!.Id, Is.EqualTo("tradegame"));
    }

    [Test]
    public void ReadFrom_AFolderPackWithNoManifest_IsManifestMissingNamingThePackAndTheFile()
    {
        using var folder = TestFolder.Create();
        folder.Write("defs/thing.json", "{}");
        var pack = FolderPack.Open(Pack, folder.Path).Pack!;

        var fault = PackManifest.ReadFrom(pack).Error!;

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.ManifestMissing));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Reading));
        Assert.That(fault.Where.Pack, Is.EqualTo(Pack));
        Assert.That(fault.Where.Path, Is.EqualTo(PackManifest.FileName));
    }

    [Test]
    public void Read_NotValidJson_IsTheReadersOwnFaultAtItsLine()
    {
        var fault = Fault("""
            {
              "id": "a"
              "version": "0.1.0"
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingComma));
        Assert.That(fault.Where.Line, Is.EqualTo(3));
    }

    [Test]
    public void Read_AFieldNoManifestHas_IsUnknownFieldAtItsLineNamingIt()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "autor": "someone"
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.UnknownField));
        Assert.That(fault.Where.Line, Is.EqualTo(3));
        Assert.That(fault.Ids.Single(), Is.EqualTo("autor"));
    }

    // A9: the reader keeps a string's escapes as written, so an escaped field name is not the field it spells.
    [Test]
    public void Read_AFieldNameWrittenWithAnEscape_IsUnknownField()
    {
        // The first field name is written with a \u escape that spells "id"; the backslash is a real one.
        var fault = Fault("{ \"i\\u0064\": \"a\", \"version\": \"0.1.0\", \"gameVersions\": \"(,)\" }");

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.UnknownField));
    }

    [TestCase("""{ "id": 7, "version": "0.1.0", "gameVersions": "(,)" }""", "id")]
    [TestCase("""{ "id": "a", "version": [], "gameVersions": "(,)" }""", "version")]
    [TestCase("""{ "id": "a", "version": "0.1.0", "gameVersions": null }""", "gameVersions")]
    [TestCase("""{ "id": "a", "version": "0.1.0", "gameVersions": "(,)", "dependencies": "base" }""", "dependencies")]
    [TestCase("""{ "id": "a", "version": "0.1.0", "gameVersions": "(,)", "dependencies": [1] }""", "dependencies")]
    [TestCase("""{ "id": "a", "version": "0.1.0", "gameVersions": "(,)", "carriesCode": "yes" }""", "carriesCode")]
    public void Read_AFieldOfTheWrongType_IsWrongFieldTypeNamingTheField(string text, string field)
    {
        var fault = Fault(text);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
        Assert.That(fault.Ids.Single(), Is.EqualTo(field));
    }

    [Test]
    public void Read_AManifestThatIsNotAnObject_IsWrongFieldType()
    {
        Assert.That(Fault("[]").Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
    }

    [TestCase("""{ "version": "0.1.0", "gameVersions": "(,)" }""", "id")]
    [TestCase("""{ "id": "a", "gameVersions": "(,)" }""", "version")]
    [TestCase("""{ "id": "a", "version": "0.1.0" }""", "gameVersions")]
    public void Read_WithoutARequiredField_IsMissingFieldNamingIt(string text, string field)
    {
        var fault = Fault(text);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingField));
        Assert.That(fault.Ids.Single(), Is.EqualTo(field));
        Assert.That(fault.Where.Line, Is.EqualTo(1));
    }

    [TestCase("Trade")]
    [TestCase("trade game")]
    [TestCase("")]
    [TestCase("trade:game")]
    public void Read_AMalformedPackId_IsMalformedPackIdAtItsLineNamingIt(string id)
    {
        var fault = Fault($$"""
            {
              "id": "{{id}}",
              "version": "0.1.0", "gameVersions": "(,)"
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedPackId));
        Assert.That(fault.Where.Line, Is.EqualTo(2));
        Assert.That(fault.Ids.Single(), Is.EqualTo(id));
    }

    [Test]
    public void Read_APackIdOverTheLengthLimit_IsMalformedPackId()
    {
        var id = new string('a', NamespacedId.MaxPackIdLength + 1);

        Assert.That(
            Fault($$"""{ "id": "{{id}}", "version": "0.1.0", "gameVersions": "(,)" }""").Kind,
            Is.EqualTo(ContentErrorKind.MalformedPackId));
    }

    // The engine names its own systems, metrics and benchmark scenarios 'engine:...', so a pack with that ID
    // could later declare a def whose whole ID is one of them.
    [Test]
    public void Read_ThePackIdEngine_IsReservedPackIdAtItsLine()
    {
        var fault = Fault("""
            {
              "id": "engine",
              "version": "0.1.0", "gameVersions": "(,)"
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.ReservedPackId));
        Assert.That(fault.Where.Line, Is.EqualTo(2));
        Assert.That(fault.Ids.Single(), Is.EqualTo("engine"));
    }

    [Test]
    public void Read_AMalformedDependencyId_IsMalformedPackIdAtTheEntrysLine()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [
                "good",
                "Bad One"
              ]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedPackId));
        Assert.That(fault.Where.Line, Is.EqualTo(5));
        Assert.That(fault.Ids.Single(), Is.EqualTo("Bad One"));
    }

    [TestCase("1.2")]
    [TestCase("1.2.3-beta")]
    [TestCase("01.2.3")]
    [TestCase("")]
    public void Read_AMalformedVersion_IsMalformedVersionAtItsLineNamingIt(string version)
    {
        var fault = Fault($$"""
            {
              "id": "a",
              "version": "{{version}}",
              "gameVersions": "(,)"
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedVersion));
        Assert.That(fault.Where.Line, Is.EqualTo(3));
        Assert.That(fault.Ids.Single(), Is.EqualTo(version));
    }

    [TestCase("1.0.0")]
    [TestCase(">=1.0.0")]
    [TestCase("[2.0.0,1.0.0]")]
    [TestCase("(1.0.0,1.0.1)")]      // excluded bounds with no version between them, so no game could load it
    [TestCase("")]
    public void Read_AMalformedGameVersionRange_IsMalformedGameVersionsAtItsLineNamingIt(string range)
    {
        var fault = Fault($$"""
            {
              "id": "a", "version": "0.1.0",
              "gameVersions": "{{range}}"
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedGameVersions));
        Assert.That(fault.Where.Line, Is.EqualTo(3));
        Assert.That(fault.Ids.Single(), Is.EqualTo(range));
    }

    // A fault names the first thing wrong, so a modder fixes one thing at a time rather than reading a list
    // whose later entries the first fault may have caused.
    [Test]
    public void Read_SeveralFaults_ReportsTheFirstOneInTheFile()
    {
        var fault = Fault("""
            {
              "id": "Bad",
              "version": "nope",
              "gameVersions": "nope"
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedPackId));
    }

    [Test]
    public void DuplicateIdFault_EveryPackWithItsOwnId_IsNull()
    {
        var one = Readable("""{ "id": "one", "version": "0.1.0", "gameVersions": "(,)" }""");
        var other = Readable("""{ "id": "other", "version": "0.1.0", "gameVersions": "(,)" }""", "otherpack");

        Assert.That(PackManifest.DuplicateIdFault([one, other]), Is.Null);
    }

    [Test]
    public void DuplicateIdFault_TwoPacksClaimingOneId_NamesBothSources()
    {
        var text = """{ "id": "same", "version": "0.1.0", "gameVersions": "(,)" }""";
        var one = Readable(text, "firstpack");
        var other = Readable(text, "secondpack");

        var fault = PackManifest.DuplicateIdFault([one, other])!;

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.DuplicatePackId));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Reading));
        Assert.That(fault.Where.Pack, Is.EqualTo("firstpack"));
        Assert.That(fault.Also!.Value.Pack, Is.EqualTo("secondpack"));
        Assert.That(fault.Ids.Single(), Is.EqualTo("same"));
    }

    [Test]
    public void DuplicateIdFault_NoPacksAtAll_IsNull()
    {
        Assert.That(PackManifest.DuplicateIdFault([]), Is.Null);
    }

    // The object form of an entry is what carries a range: a pack ID and the versions of it this pack needs.
    [Test]
    public void Read_ADependencyWithARange_GivesItsIdAndTheRangeItNeeds()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [{ "id": "base", "versions": "[1.2.0,2.0.0)" }]
            }
            """);

        var dependency = manifest.Dependencies.Single();
        Assert.That(dependency.Id, Is.EqualTo("base"));
        Assert.That(dependency.Versions!.Value.ToString(), Is.EqualTo("[1.2.0,2.0.0)"));
    }

    // Every pack written before dependency ranges existed names its dependencies this way, and an entry that
    // carries no range means what it has always meant: any version of that pack.
    [Test]
    public void Read_ADependencyNamedByIdAlone_CarriesNoRange()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": ["base"]
            }
            """);

        Assert.That(manifest.Dependencies.Single().Id, Is.EqualTo("base"));
        Assert.That(manifest.Dependencies.Single().Versions, Is.Null);
    }

    [Test]
    public void Read_ADependencyEntryNamingOnlyItsId_CarriesNoRange()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [{ "id": "base" }]
            }
            """);

        Assert.That(manifest.Dependencies.Single().Id, Is.EqualTo("base"));
        Assert.That(manifest.Dependencies.Single().Versions, Is.Null);
    }

    [Test]
    public void Read_BothFormsOfEntryInOneManifest_KeepsEachAsItWasWritten()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": ["base", { "id": "other.pack", "versions": "[1.2.3]" }]
            }
            """);

        Assert.That(manifest.Dependencies.Select(each => each.Id), Is.EqualTo(WholeDependencies));
        Assert.That(manifest.Dependencies[0].Versions, Is.Null);
        Assert.That(manifest.Dependencies[1].Versions!.Value.ToString(), Is.EqualTo("[1.2.3]"));
    }

    // The ID and the range are two different things for a modder to fix, so each keeps its own line.
    [Test]
    public void Read_ADependencyWrittenOverSeveralLines_GivesTheIdAndTheRangeTheirOwnLines()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [
                {
                  "id": "base",
                  "versions": "[1.2.0,)"
                }
              ]
            }
            """);

        var dependency = manifest.Dependencies.Single();
        Assert.That(dependency.Where.Line, Is.EqualTo(5));
        Assert.That(dependency.VersionsWhere.Line, Is.EqualTo(6));
    }

    [TestCase("1.2.0")]
    [TestCase(">=1.2.0")]
    [TestCase("[2.0.0,1.0.0]")]
    [TestCase("(1.0.0,1.0.1)")]      // excluded bounds with no version between them, so no pack could match it
    [TestCase("")]
    public void Read_ADependencyRangeThatIsNotARange_IsMalformedDependencyVersionsAtItsLineNamingIt(string range)
    {
        var fault = Fault($$"""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [
                { "id": "base", "versions": "{{range}}" }
              ]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedDependencyVersions));
        Assert.That(fault.Where.Line, Is.EqualTo(4));
        Assert.That(fault.Ids.Single(), Is.EqualTo(range));
    }

    [Test]
    public void Read_ADependencyEntryWithNoPackId_IsMissingFieldAtTheEntrysLineNamingTheIdField()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [
                { "versions": "[1.2.0,)" }
              ]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingField));
        Assert.That(fault.Where.Line, Is.EqualTo(4));
        Assert.That(fault.Ids.Single(), Is.EqualTo("id"));
    }

    // Optional dependencies, load-before rules and incompatibilities are not fields yet, so a pack cannot
    // write one and be left believing it was understood.
    [Test]
    public void Read_ADependencyEntryWithAFieldItDoesNotHave_IsUnknownFieldAtItsLineNamingIt()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [
                { "id": "base", "optional": true }
              ]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.UnknownField));
        Assert.That(fault.Where.Line, Is.EqualTo(4));
        Assert.That(fault.Ids.Single(), Is.EqualTo("optional"));
    }

    [TestCase("""{ "id": 7, "versions": "(,)" }""", "id")]
    [TestCase("""{ "id": "base", "versions": 7 }""", "versions")]
    [TestCase("""{ "id": "base", "versions": null }""", "versions")]
    [TestCase("""{ "id": "base", "versions": ["(,)"] }""", "versions")]
    public void Read_ADependencyEntrysFieldOfTheWrongType_IsWrongFieldTypeNamingTheField(string entry, string field)
    {
        var fault = Fault($$"""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [{{entry}}]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
        Assert.That(fault.Ids.Single(), Is.EqualTo(field));
    }

    [Test]
    public void Read_AMalformedPackIdInADependencyEntry_IsMalformedPackIdAtTheIdsLineNamingIt()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [
                { "id": "Bad One", "versions": "(,)" }
              ]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedPackId));
        Assert.That(fault.Where.Line, Is.EqualTo(4));
        Assert.That(fault.Ids.Single(), Is.EqualTo("Bad One"));
    }

    [TestCase("7")]
    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("true")]
    public void Read_ADependencyEntryOfNeitherForm_IsWrongFieldTypeNamingDependencies(string entry)
    {
        var fault = Fault($$"""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "dependencies": [{{entry}}]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
        Assert.That(fault.Ids.Single(), Is.EqualTo("dependencies"));
    }

    // The assemblies a pack carries, which is what the loader is told to load and nothing else: each entry
    // names a path inside the pack and says whether that assembly is part of the simulation or presentation.
    [Test]
    public void Read_AManifestNamingItsAssemblies_GivesEachPathAndWhatItRuns()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [
                { "path": "bin/Mod.dll", "runs": "simulation" },
                { "path": "bin/Mod.Ui.dll", "runs": "presentation" }
              ]
            }
            """);

        Assert.That(manifest.Assemblies.Select(each => each.Path), Is.EqualTo(WholeAssemblies));
        Assert.That(manifest.Assemblies[0].Runs, Is.EqualTo(PackAssemblyRuns.Simulation));
        Assert.That(manifest.Assemblies[1].Runs, Is.EqualTo(PackAssemblyRuns.Presentation));
    }

    // A headless host skips a pack's presentation assembly and a game loads it, so which entry was skipped
    // has to be pointed at by the line the modder wrote it on.
    [Test]
    public void Read_AssembliesOneToALine_GivesEachItsOwnLine()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [
                { "path": "bin/Mod.dll", "runs": "simulation" },
                { "path": "bin/Mod.Ui.dll", "runs": "presentation" }
              ]
            }
            """);

        Assert.That(manifest.Assemblies[0].Where.Line, Is.EqualTo(5));
        Assert.That(manifest.Assemblies[1].Where.Line, Is.EqualTo(6));
        Assert.That(manifest.Assemblies[0].Where.Path, Is.EqualTo(PackManifest.FileName));
    }

    // The order the entries were written in is the order they load in, so a pack whose second assembly uses
    // the first one is loaded the way its author meant.
    [Test]
    public void Read_AssembliesInOneManifest_KeepsThemInTheOrderTheyWereWritten()
    {
        var manifest = Readable("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [
                { "runs": "presentation", "path": "bin/Mod.Ui.dll" },
                { "path": "bin/Mod.dll", "runs": "simulation" }
              ]
            }
            """);

        Assert.That(manifest.Assemblies[0].Path, Is.EqualTo("bin/Mod.Ui.dll"));
        Assert.That(manifest.Assemblies[1].Path, Is.EqualTo("bin/Mod.dll"));
    }

    // A pack that says it carries code and names nothing would load no code at all, which is the one way a
    // mod can be installed, enabled and silently do nothing.
    [Test]
    public void Read_CarriesCodeAndNoAssemblyNamed_IsCodeWithNoAssemblyNamedAtTheFieldsLine()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.CodeWithNoAssemblyNamed));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Reading));
        Assert.That(fault.Where.Pack, Is.EqualTo(Pack));
        Assert.That(fault.Where.Path, Is.EqualTo(PackManifest.FileName));
        Assert.That(fault.Where.Line, Is.EqualTo(3));
        Assert.That(fault.Ids.Single(), Is.EqualTo("carriesCode"));
    }

    // An empty list says the same thing as no list: the pack claims code and names none of it.
    [Test]
    public void Read_CarriesCodeAndAnEmptyAssemblyList_IsCodeWithNoAssemblyNamedAtTheFieldsLine()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": []
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.CodeWithNoAssemblyNamed));
        Assert.That(fault.Where.Line, Is.EqualTo(3));
    }

    // The other half of the same disagreement: a game shows the player 'this pack carries code' from
    // carriesCode alone, so an assembly named under a pack that says it carries none would run unannounced.
    [TestCase("""
        {
          "id": "a", "version": "0.1.0", "gameVersions": "(,)",
          "assemblies": [{ "path": "bin/Mod.dll", "runs": "simulation" }]
        }
        """)]
    [TestCase("""
        {
          "id": "a", "version": "0.1.0", "gameVersions": "(,)",
          "carriesCode": false,
          "assemblies": [{ "path": "bin/Mod.dll", "runs": "simulation" }]
        }
        """)]
    public void Read_AnAssemblyNamedWithoutCarriesCode_IsAssemblyNamedWithoutCodeAtTheEntrysLine(string text)
    {
        var fault = Fault(text);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.AssemblyNamedWithoutCode));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Reading));
        Assert.That(fault.Where.Path, Is.EqualTo(PackManifest.FileName));
        Assert.That(fault.Ids.Single(), Is.EqualTo("bin/Mod.dll"));
    }

    // A path is what the loader opens, so one that climbs out of the pack, names a drive or is written the
    // way one operating system writes paths has to be refused where the modder wrote it, not when it is read.
    // A9: the reader keeps a string's escapes as written, so the path a backslash case names is the escape
    // the file holds - which is itself a path with a backslash in it, and refused for that.
    [TestCase("../outside.dll", TestName = "Read_AnAssemblyPathLeavingThePack_IsPathNotInsidePack(climbs out)")]
    [TestCase("/bin/Mod.dll", TestName = "Read_AnAssemblyPathLeavingThePack_IsPathNotInsidePack(absolute)")]
    [TestCase("C:/Mod.dll", TestName = "Read_AnAssemblyPathLeavingThePack_IsPathNotInsidePack(a drive)")]
    [TestCase("bin\\\\Mod.dll", TestName = "Read_AnAssemblyPathLeavingThePack_IsPathNotInsidePack(backslash)")]
    [TestCase("", TestName = "Read_AnAssemblyPathLeavingThePack_IsPathNotInsidePack(empty)")]
    [TestCase("bin//Mod.dll", TestName = "Read_AnAssemblyPathLeavingThePack_IsPathNotInsidePack(empty folder)")]
    public void Read_AnAssemblyPathLeavingThePack_IsPathNotInsidePackAtTheEntrysLine(string path)
    {
        var fault = Fault($$"""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [
                { "path": "{{path}}", "runs": "simulation" }
              ]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.PathNotInsidePack));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Reading));
        Assert.That(fault.Where.Pack, Is.EqualTo(Pack));
        Assert.That(fault.Where.Path, Is.EqualTo(PackManifest.FileName));
        Assert.That(fault.Where.Line, Is.EqualTo(5));
        Assert.That(fault.Ids.Single(), Is.EqualTo(path));
    }

    // A modder renames the file or forgets to copy it in, and the pack would otherwise look sound until the
    // run that tries to load it, with nothing to say which line named a file that was never there.
    [Test]
    public void ReadFrom_AnAssemblyThePackDoesNotHold_IsFileNotInPackAtTheEntrysLine()
    {
        using var folder = TestFolder.Create();
        folder.Write(PackManifest.FileName, Whole);
        folder.Write("bin/Mod.dll", "not really an assembly, but a file the pack holds");
        var pack = FolderPack.Open(Pack, folder.Path).Pack!;

        var fault = PackManifest.ReadFrom(pack).Error!;

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Reading));
        Assert.That(fault.Where.Pack, Is.EqualTo(Pack));
        Assert.That(fault.Where.Path, Is.EqualTo(PackManifest.FileName));
        Assert.That(fault.Where.Line, Is.EqualTo(9));
        Assert.That(fault.Ids.Single(), Is.EqualTo("bin/Mod.Ui.dll"));
    }

    // Reading the bytes alone cannot say whether the pack holds the file, so only the overload that was
    // given the pack may refuse one - and it must not refuse a pack that does hold what it named.
    [Test]
    public void Read_AnAssemblyNamedWithNoPackToLookIn_ReadsIt()
    {
        var manifest = Readable(Whole);

        Assert.That(manifest.Assemblies, Has.Length.EqualTo(2));
    }

    [Test]
    public void Read_AnAssemblyEntryWithNoPath_IsMissingFieldNamingThePathField()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [{ "runs": "simulation" }]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingField));
        Assert.That(fault.Where.Line, Is.EqualTo(4));
        Assert.That(fault.Ids.Single(), Is.EqualTo("path"));
    }

    // Without the mark an entry would take whichever half of the engine the type happens to start as, so a
    // modder who leaves it out would have presentation code loaded into the simulation.
    [Test]
    public void Read_AnAssemblyEntryWithNoRuns_IsMissingFieldNamingTheRunsField()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [{ "path": "bin/Mod.dll" }]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingField));
        Assert.That(fault.Where.Line, Is.EqualTo(4));
        Assert.That(fault.Ids.Single(), Is.EqualTo("runs"));
    }

    [Test]
    public void Read_AnAssemblyThatRunsSomewhereElse_IsWrongFieldTypeNamingWhatWasWritten()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [{ "path": "bin/Mod.dll", "runs": "Simulation" }]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
        Assert.That(fault.Ids.Single(), Is.EqualTo("Simulation"));
    }

    [Test]
    public void Read_AnAssemblyEntryWithAFieldThatIsNotItsOwn_IsUnknownFieldNamingIt()
    {
        var fault = Fault("""
            {
              "id": "a", "version": "0.1.0", "gameVersions": "(,)",
              "carriesCode": true,
              "assemblies": [{ "path": "bin/Mod.dll", "runs": "simulation", "tier": "L" }]
            }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.UnknownField));
        Assert.That(fault.Ids.Single(), Is.EqualTo("tier"));
    }

    [TestCase(""" "assemblies": "bin/Mod.dll" """, TestName = "Read_AssembliesNotAListOfEntries_IsWrongFieldType(a path alone)")]
    [TestCase(""" "assemblies": ["bin/Mod.dll"] """, TestName = "Read_AssembliesNotAListOfEntries_IsWrongFieldType(a list of paths)")]
    [TestCase(""" "assemblies": [1] """, TestName = "Read_AssembliesNotAListOfEntries_IsWrongFieldType(a number)")]
    public void Read_AssembliesNotAListOfEntries_IsWrongFieldTypeNamingTheField(string field)
    {
        var fault = Fault($$"""
            { "id": "a", "version": "0.1.0", "gameVersions": "(,)", "carriesCode": true, {{field}} }
            """);

        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
        Assert.That(fault.Ids.Single(), Is.EqualTo("assemblies"));
    }

    private static PackManifest Readable(string text, string pack = Pack)
    {
        var read = PackManifest.Read(pack, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Null, "expected no fault but got one");
        return read.Manifest!;
    }

    private static ContentError Fault(string text)
    {
        var read = PackManifest.Read(Pack, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Not.Null, "expected a fault but the manifest was read");
        return read.Error!;
    }
}
