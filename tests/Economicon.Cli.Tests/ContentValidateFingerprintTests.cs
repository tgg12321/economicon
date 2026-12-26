// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Mods;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What content a run would be made with, through the verb an agent and a modder run: <c>econ content
/// validate</c> prints the fingerprint and, with <c>--json</c>, the three parts it is made of, so a mismatch
/// between two machines or two saves can be read off the output of each (work/m3-fingerprint/goal.md). The
/// def types and the modules reach the verb in-process until the mod loader exists (M6), as they do for every
/// other verb a mod takes part in.
/// </summary>
public class ContentValidateFingerprintTests
{
    // The mod's module as the catalog of a host that loaded it holds it, which is what the module part of a
    // fingerprint is taken over.
    private static readonly FingerprintedModule TheModsModule =
        new(new NamespacedId("testmod:mod"), new ModuleVersion(2, 1, 0));

    private static readonly string[] TheSampleBasePackAlone = ["sample 1.0.0"];

    private static readonly string[] TheModsModuleAlone = ["testmod:mod 2.1.0"];

    private static readonly string[] TheSampleBasePackThenAModOfItsOwn = ["sample 1.0.0", "mod 1.0.0"];

    [Test]
    public void ContentValidate_TheSampleBasePack_PrintsTheFingerprintAndItsThreeParts()
    {
        var run = Validate([BasePack.Folder]);

        using var report = JsonDocument.Parse(run.Output);
        var fingerprint = report.RootElement.GetProperty("fingerprint");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(fingerprint.GetProperty("value").GetString(), Does.StartWith("0x").And.Length.EqualTo(18));
            Assert.That(PacksOf(fingerprint), Is.EqualTo(TheSampleBasePackAlone));
            Assert.That(ModulesOf(fingerprint), Is.Not.Empty);
            Assert.That(
                fingerprint.GetProperty("contentHash").GetString(),
                Does.StartWith("0x").And.Length.EqualTo(18));
        });
    }

    // Without this the verb could print a number of its own making: a second computation beside the engine's
    // would drift from what a save, a replay or a joining client compares.
    [Test]
    public void ContentValidate_TheSampleBasePack_PrintsTheValueTheEnginesOwnApiTakes()
    {
        var run = Validate([BasePack.Folder], new ModuleCatalog(() => new WorkshopModule()));

        using var report = JsonDocument.Parse(run.Output);
        Assert.That(
            report.RootElement.GetProperty("fingerprint").GetProperty("value").GetString(),
            Is.EqualTo(FingerprintOf(BasePack.Folder).ToString()));
    }

    [Test]
    public void ContentValidate_AHostWhoseCatalogCarriesAMod_ListsTheModsModuleWithItsVersion()
    {
        var run = Validate([BasePack.Folder], new ModuleCatalog(() => new WorkshopModule()));

        using var report = JsonDocument.Parse(run.Output);
        Assert.That(
            ModulesOf(report.RootElement.GetProperty("fingerprint")), Is.EqualTo(TheModsModuleAlone));
    }

    /// <summary>
    /// The number this verb prints for a set of packs that carry code is the number a run over the same packs
    /// takes: the verb hashes the assemblies the loader opened and no module is made to get them
    /// (work/m6-code-fingerprint/goal.md, Done when, last item). Without the code part two builds of one mod
    /// under one version would print one number here and be told apart everywhere else.
    /// </summary>
    [Test]
    public void ContentValidate_APackCarryingAMod_PrintsTheValueTakenOverTheCodeThatPackLoaded()
    {
        using var folder = PackFolder.Create();
        var carrier = folder.PackCarrying("carrier", TheModsAssembly);

        var run = Validate([carrier], new ModuleCatalog(() => new WorkshopModule()));

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(
                ValueOf(run), Is.EqualTo(FingerprintOf(carrier, overTheCodeItCarries: true).ToString()));
            Assert.That(ValueOf(run), Is.Not.EqualTo(FingerprintOf(carrier).ToString()));
        });
    }

    [Test]
    public void ContentValidate_TheSameSourcesTwice_PrintsTheSameFingerprint()
    {
        var first = Validate([BasePack.Folder]);
        var again = Validate([BasePack.Folder]);

        Assert.That(ValueOf(again), Is.EqualTo(ValueOf(first)));
    }

    // The fingerprint covers what the packs declare, not where they lie: two players with the same mods
    // installed in different folders are on the same content.
    [Test]
    public void ContentValidate_ThePackFoldersCopiedElsewhereOnDisk_PrintsTheSameFingerprint()
    {
        using var folder = PackFolder.Create();

        var here = Validate([BasePack.Folder]);
        var elsewhere = Validate([CopiedUnder(folder.Path, BasePack.Folder)]);

        Assert.That(ValueOf(elsewhere), Is.EqualTo(ValueOf(here)));
    }

    // A pack set the loader refused never reached the def stage, so the line has to name the faults as the
    // reason it took no fingerprint: the def types did reach this run.
    // A fingerprint is only worth printing if it can be compared whole: a pack or module list cut to the
    // page the reader asked for would read as agreement between two machines that loaded different content.
    [Test]
    public void ContentValidate_WithAPageSmallerThanThePackSet_StillPrintsEveryPackOfTheFingerprint()
    {
        using var folder = PackFolder.Create();
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "sample"));

        var run = Validate([BasePack.Folder, mod], options: ["--limit", "1"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.That(
            PacksOf(report.RootElement.GetProperty("fingerprint")),
            Is.EqualTo(TheSampleBasePackThenAModOfItsOwn));
    }

    [Test]
    public void ContentValidate_APackSetTheLoaderRefused_SaysTheFaultsAreWhyNoFingerprintWasTaken()
    {
        using var folder = PackFolder.Create();
        var mod = folder.Pack("mod", PackFolder.Manifest("mod", dependencies: "nothing-loaded-it"));

        var run = ContentChecked.TextOf(mod);

        Assert.That(run.Output, Does.Contain("fingerprint: not taken, the content has faults"));
    }

    /// <summary>
    /// The fingerprint of what <paramref name="source"/> loads as, taken through the public API alone, run by
    /// a host whose catalog carries the mod's module and nothing else.
    /// </summary>
    private static ContentFingerprint FingerprintOf(string source, bool overTheCodeItCarries = false)
    {
        var defTypes = ModuleDefTypes.Of(Registered());
        using var packs = PackSet.Open([source]);
        var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]));
        var code = overTheCodeItCarries ? LoadedCode.Of(packs).Fingerprinted : [];
        return ContentFingerprint.Of(load, packs, defTypes, [TheModsModule], code);
    }

    // The mod's assembly as any pack's bytes: read off the disk beside these tests and written into a pack
    // folder, so the loader reaches it the way it reaches a modder's.
    private static byte[] TheModsAssembly =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestMod.dll"));

    private static string? ValueOf((int ExitCode, string Output, string Error) run)
    {
        using var report = JsonDocument.Parse(run.Output);
        return report.RootElement.GetProperty("fingerprint").GetProperty("value").GetString();
    }

    private static string[] PacksOf(JsonElement fingerprint) => OneLineEach(fingerprint, "packs");

    private static string[] ModulesOf(JsonElement fingerprint) => OneLineEach(fingerprint, "modules");

    private static string[] OneLineEach(JsonElement fingerprint, string part) =>
        [.. fingerprint.GetProperty(part).EnumerateArray().Select(
            each => $"{each.GetProperty("id").GetString()} {each.GetProperty("version").GetString()}")];

    /// <summary>A copy of a pack's folder under another folder, as another machine's install holds it.</summary>
    private static string CopiedUnder(string folder, string source)
    {
        var into = Path.Combine(folder, Path.GetFileName(source));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var at = Path.Combine(into, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            File.Copy(file, at);
        }

        return into;
    }

    private static (int ExitCode, string Output, string Error) Validate(
        string[] sources, ModuleCatalog? catalog = null, string[]? options = null)
    {
        string[] arguments = ["content", "validate", .. sources, "--json", .. options ?? []];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, Registered(), catalog);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }

    /// <summary>The modules whose def types and rule values the verb checks the packs against.</summary>
    private static IModule[] Registered() => [new SampleModule(), new EngineDefsModule()];
}
