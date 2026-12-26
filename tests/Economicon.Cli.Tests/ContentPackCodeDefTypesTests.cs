// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content</c> reads a pack set against the def types the packs' own code brings, not only against
/// the ones this binary was built with. A game's pack and a mod's pack declare their def types in a module,
/// and a module reaches a load through code: without this, every def file of a game built on the engine is a
/// def of a type nobody registered, and no tool can read a game's content
/// (work/m7-new-game-guide/progress.md, T2).
/// </summary>
public class ContentPackCodeDefTypesTests
{
    // Design section 9: 0 no faults, 1 content faults, 4 no def of that name.
    private const int Ok = 0;

    private const int ContentFaults = 1;

    private const int NothingOfThatName = 4;

    private const string Defs = "defs/one.json";

    private static readonly DefTypeUnderTest Mod = DefTypeUnderTest.Mod;

    /// <summary>The stand-in mod's assembly, built beside these tests: a pack carrying a game's own code.</summary>
    private static byte[] TheModsAssembly =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestMod.dll"));

    [Test]
    public void ContentValidate_APackWhoseOwnCodeBringsItsDefType_ChecksItsDefs_AndFindsNoFault()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarrying(Mod.PackId, TheModsAssembly, (Defs, Mod.File()));

        var run = Run(["content", "validate", carrier, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Output);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True, run.Output);
            Assert.That(
                report.RootElement.GetProperty("defsChecked").GetBoolean(),
                Is.True,
                "the pack's own code says what fields its defs have, so its defs were checked");
        });
    }

    // The same pack without its code is the fault it has always been: nothing then says what fields a def of
    // the type has, and the def file names a type nobody registered.
    [Test]
    public void ContentValidate_ThatPackWithoutTheCodeThatBringsItsDefType_FaultsOnTheTypeNobodyRegistered()
    {
        using var packs = PackFolder.Create();
        var plain = packs.Pack(Mod.PackId, PackFolder.Manifest(Mod.PackId), (Defs, Mod.File()));

        var run = Run(["content", "validate", plain, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var fault = report.RootElement.GetProperty("errors").GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ContentFaults), run.Output);
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("unknown-def-type"));
            Assert.That(fault.GetProperty("ids")[0].GetString(), Is.EqualTo(WidgetPack.WidgetType.ToString()));
        });
    }

    [Test]
    public void ContentDef_ADefOfATypeOnlyThePacksOwnCodeBrings_PrintsItWithItsFields()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarrying(Mod.PackId, TheModsAssembly, (Defs, Mod.File()));

        var run = Run(["content", "def", "--id", Mod.DefId.ToString(), carrier, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Output);
            Assert.That(def.GetProperty("id").GetString(), Is.EqualTo(Mod.DefId.ToString()));
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo(WidgetPack.WidgetType.ToString()));
            Assert.That(def.GetProperty("fields").GetProperty("total").GetInt32(), Is.GreaterThan(0));
        });
    }

    // Without the code the def is not there to print, which is the verb's own code and not a fault of a pack.
    [Test]
    public void ContentDef_ThatDefInThePackWithoutItsCode_ExitsWithTheCodeForNothingOfThatName()
    {
        using var packs = PackFolder.Create();
        var plain = packs.Pack(Mod.PackId, PackFolder.Manifest(Mod.PackId), (Defs, Mod.File()));

        var run = Run(["content", "def", "--id", Mod.DefId.ToString(), plain, "--json"]);

        Assert.That(run.ExitCode, Is.EqualTo(ContentFaults).Or.EqualTo(NothingOfThatName), run.Output);
        Assert.That(run.Output, Does.Not.Contain(Mod.Whole));
    }

    // The modules a pack brings are modules a run over it would be made with, so they are in the fingerprint
    // that says what such a run runs on: two machines reading these packs agree on what they hold.
    [Test]
    public void ContentValidate_APackBringingItsOwnModule_CountsThatModuleInTheFingerprint()
    {
        using var packs = PackFolder.Create();
        var carrier = packs.PackCarrying(Mod.PackId, TheModsAssembly, (Defs, Mod.File()));

        var run = Run(["content", "validate", carrier, "--json"]);

        var modules = JsonDocument.Parse(run.Output).RootElement.GetProperty("fingerprint")
            .GetProperty("modules").EnumerateArray().Select(module => module.GetProperty("id").GetString());
        Assert.That(modules, Does.Contain("testmod:widgets"), run.Output);
    }

    private static (int ExitCode, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        TestContext.Out.WriteLine(error.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
