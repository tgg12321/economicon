// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content code</c>: the code packs of a pack set, each with its assemblies, the half of the engine
/// each runs in, the tier stamped on the ones a headless host loads and the reason it left the rest alone
/// (work/m6-mod-loader/goal.md, Done when, "The host can show it"). A game shows a player this list before
/// any of that code runs; this is the same list as JSON.
/// </summary>
public class ContentCodeTests
{
    private const int Ok = 0;

    private const int UsageError = 2;

    // The tier the stand-in mod's assembly is stamped with, which the loader reads off the assembly itself.
    private const string Lockstep = "L";

    // How many presentation assemblies the pack of the paging tests names beside its mod: more than any page
    // of these tests holds, so what is printed is a page of them and not all of them.
    private const int Screens = 40;

    /// <summary>
    /// The stand-in mod's assembly, built beside these tests. A pack carrying these bytes is a pack carrying
    /// a mod.
    /// </summary>
    private static byte[] TheModsAssembly =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestMod.dll"));

    [Test]
    public void ContentCode_APackCarryingAModAndItsScreens_ListsTheSimulationHalfWithItsTier_AndTheScreensSkipped()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarryingBothHalves("carrier", TheModsAssembly);

        var run = Run(["content", "code", carrier, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var code = report.RootElement.GetProperty("code");
        var pack = Shown(code, 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(code.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(code.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(code.GetProperty("shown").GetArrayLength(), Is.EqualTo(1));
            Assert.That(pack.GetProperty("id").GetString(), Is.EqualTo("carrier"));
            Assert.That(pack.GetProperty("version").GetString(), Is.EqualTo("1.0.0"));
            Assert.That(pack.GetProperty("assemblies").GetProperty("total").GetInt32(), Is.EqualTo(2));

            var simulation = Assembly(pack, 0);
            Assert.That(simulation.GetProperty("path").GetString(), Is.EqualTo(PackFolder.CodePath));
            Assert.That(simulation.GetProperty("runs").GetString(), Is.EqualTo("simulation"));
            Assert.That(simulation.GetProperty("tier").GetString(), Is.EqualTo(Lockstep));
            Assert.That(simulation.GetProperty("loaded").GetBoolean(), Is.True);
            Assert.That(simulation.GetProperty("skipped").ValueKind, Is.EqualTo(JsonValueKind.Null));

            var screens = Assembly(pack, 1);
            Assert.That(screens.GetProperty("path").GetString(), Is.EqualTo(PackFolder.PresentationCodePath));
            Assert.That(screens.GetProperty("runs").GetString(), Is.EqualTo("presentation"));

            // The bytes of both halves are the same assembly, so a tier here would be the simulation half's:
            // nothing but leaving the file unread can leave it empty.
            Assert.That(screens.GetProperty("tier").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(screens.GetProperty("loaded").GetBoolean(), Is.False);
            Assert.That(screens.GetProperty("skipped").GetString(), Is.Not.Empty);
        });
    }

    /// <summary>
    /// The hash of every file of the pack whose bytes became an assembly, which is the code part of the
    /// fingerprint a run over these packs takes (work/m6-code-fingerprint/goal.md, Done when, last item). A
    /// private library no manifest names is in it too: its bytes ran, so a rebuild of it changes the run.
    /// </summary>
    [Test]
    public void ContentCode_APackCarryingAModAndItsOwnLibrary_HashesEveryFileItsBytesBecameAnAssembly()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarryingItsOwnLibrary(
            "carrier", TheLateLibraryMod, TheLibraryItIsBuiltOn);

        var run = Run(["content", "code", carrier, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var hashed = Shown(report.RootElement.GetProperty("code"), 0).GetProperty("hashed");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(hashed.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(hashed.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(
                PathsOf(hashed),
                Is.EqualTo(new[] { PackFolder.LibraryPath, PackFolder.CodePath }),
                "sorted by path, so neither the file system nor a thread can move it");
            Assert.That(HashesOf(hashed), Is.All.Match("^0x[0-9A-F]{16}$"));
            Assert.That(HashesOf(hashed)[0], Is.Not.EqualTo(HashesOf(hashed)[1]));
        });
    }

    // A presentation assembly has no hash at all: a headless host never opens its file, so there are no
    // bytes of it to hash and nothing of it is in the fingerprint either.
    [Test]
    public void ContentCode_APackWhoseScreensWereLeftAlone_HashesTheSimulationHalfAlone()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarryingBothHalves("carrier", TheModsAssembly);

        var run = Run(["content", "code", carrier, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var hashed = Shown(report.RootElement.GetProperty("code"), 0).GetProperty("hashed");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(PathsOf(hashed), Is.EqualTo(new[] { PackFolder.CodePath }));
        });
    }

    [Test]
    public void ContentCode_WithoutJson_PrintsTheHashOfEveryFileItsBytesBecameAnAssembly()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarryingItsOwnLibrary(
            "carrier", TheLateLibraryMod, TheLibraryItIsBuiltOn);

        var run = Run(["content", "code", carrier]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(run.Output, Does.Contain("2 hashed files"));
            Assert.That(run.Output, Does.Match($"{PackFolder.CodePath} 0x[0-9A-F]{{16}}"));
            Assert.That(run.Output, Does.Match($"{PackFolder.LibraryPath} 0x[0-9A-F]{{16}}"));
        });
    }

    [Test]
    public void ContentCode_MoreCodePacksThanAPageHolds_PagesThemTheWayThePackListingDoes()
    {
        using var packs = PackFolder.Create();
        var first = packs.PackCarrying("first", TheModsAssembly);
        var second = packs.PackCarrying("second", TheModsAssembly);

        var run = Run(["content", "code", first, second, "--json", "--skip", "1", "--limit", "1"]);

        using var report = JsonDocument.Parse(run.Output);
        var code = report.RootElement.GetProperty("code");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(code.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(code.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
            Assert.That(code.GetProperty("limit").GetInt32(), Is.EqualTo(1));
            Assert.That(code.GetProperty("shown").GetArrayLength(), Is.EqualTo(1));
            Assert.That(Shown(code, 0).GetProperty("id").GetString(), Is.EqualTo("second"));
        });
    }

    [Test]
    public void ContentCode_WithoutJson_PrintsEachPacksAssembliesUnderItAsOneLineEach()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarryingBothHalves("carrier", TheModsAssembly);

        var run = Run(["content", "code", carrier]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(run.Output, Does.Contain("1 code pack"));
            Assert.That(run.Output, Does.Contain("carrier 1.0.0"));
            Assert.That(run.Output, Does.Contain($"{PackFolder.CodePath}@simulation {Lockstep} loaded"));
            Assert.That(run.Output, Does.Contain($"{PackFolder.PresentationCodePath}@presentation skipped:"));
        });
    }

    /// <summary>
    /// A pack may name any number of assemblies, so the list under each code pack is a page of its own with
    /// its total beside it, the way a def's fields are (.claude/rules/visibility.md): --limit bounds the
    /// whole answer and not only how many packs it names.
    /// </summary>
    [Test]
    public void ContentCode_APackNamingMoreAssembliesThanAPageHolds_PagesThemUnderTheirPack()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarryingManyAssemblies("carrier", TheModsAssembly, Screens);

        var run = Run(["content", "code", carrier, "--json", "--limit", "3"]);

        using var report = JsonDocument.Parse(run.Output);
        var assemblies = Shown(report.RootElement.GetProperty("code"), 0).GetProperty("assemblies");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(assemblies.GetProperty("total").GetInt32(), Is.EqualTo(Screens + 1));
            Assert.That(assemblies.GetProperty("skipped").GetInt32(), Is.Zero);
            Assert.That(assemblies.GetProperty("limit").GetInt32(), Is.EqualTo(3));
            Assert.That(assemblies.GetProperty("shown").GetArrayLength(), Is.EqualTo(3));
            Assert.That(Assembly(Shown(report.RootElement.GetProperty("code"), 0), 0)
                .GetProperty("path").GetString(), Is.EqualTo(PackFolder.CodePath));
        });
    }

    // The same bound for a person: the line over the assemblies says how many the pack names and which of
    // them this page holds, so a reader is never left thinking a pack carries three.
    [Test]
    public void ContentCode_WithoutJsonAndMoreAssembliesThanAPageHolds_SaysHowManyThePackNamesAndPrintsAPage()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarryingManyAssemblies("carrier", TheModsAssembly, Screens);

        var run = Run(["content", "code", carrier, "--limit", "3"]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(run.Output, Does.Contain($"{Screens + 1} assemblies (showing 1 to 3)"));
            Assert.That(run.Output, Does.Contain(PackFolder.ScreensPath(1)));
            Assert.That(run.Output, Does.Not.Contain(PackFolder.ScreensPath(3)));
        });
    }

    [Test]
    public void ContentCode_APackSetCarryingNoCode_ListsNoPackAndExitsZero()
    {
        using var packs = PackFolder.Create();
        var plain = packs.Pack("plain", PackFolder.Manifest("plain"));

        var run = Run(["content", "code", plain, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(report.RootElement.GetProperty("code").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(report.RootElement.GetProperty("code").GetProperty("shown").GetArrayLength(), Is.Zero);
        });
    }

    [Test]
    public void ContentCode_WithNoPack_IsAUsageError()
    {
        var run = Run(["content", "code"]);

        Assert.That(run.ExitCode, Is.EqualTo(UsageError));
    }

    /// <summary>
    /// A mod built on a private library of its own, and that library, read from the folder the build staged
    /// them in: neither lies beside these tests, so the only copy a load can reach is the pack's.
    /// </summary>
    private static byte[] TheLateLibraryMod =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "latelibrary", "TestMod.LateLibrary.dll"));

    private static byte[] TheLibraryItIsBuiltOn =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "latelibrary", "TestLibrary.dll"));

    private static string[] PathsOf(JsonElement hashed) =>
        [.. hashed.GetProperty("shown").EnumerateArray().Select(file => file.GetProperty("path").GetString()!)];

    private static string[] HashesOf(JsonElement hashed) =>
        [.. hashed.GetProperty("shown").EnumerateArray().Select(file => file.GetProperty("hash").GetString()!)];

    private static JsonElement Shown(JsonElement listing, int index) =>
        listing.GetProperty("shown")[index];

    private static JsonElement Assembly(JsonElement pack, int index) =>
        pack.GetProperty("assemblies").GetProperty("shown")[index];

    private static (int ExitCode, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }
}
