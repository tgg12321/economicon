// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The look and the wording through <c>econ content</c>: the engine's theme, style, language and text def
/// types are in the binary's own catalog, so an agent can read a style or a wording out of a pack, and see
/// what a data mod did to it, with no game and no window (.claude/rules/visibility.md). Before this they
/// were def types nobody had registered, and every one of these packs' defs was reported as being of an
/// unknown type.
/// </summary>
public class ContentThemeAndTextTests
{
    private const string PlainTable = "testpack.themes:plain-table";
    private const string PlainLine = "testpack.themes:plain-line.en";

    /// <summary>The cell fill the base pack sets on that style, and the one the data mod patches it to.</summary>
    private const string BaseSurface = "#ffffff";

    private const string ModSurface = "#4b6b32";

    private static string BasePack =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-themes-base");

    private static string ModPack =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-themes-mod");

    [Test]
    public void ContentDef_AStyleOfTheLookPack_PrintsItsDefTypeAndTheColourItSets()
    {
        var run = Run(["content", "def", "--id", PlainTable, BasePack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo("engine:ui-style"));
            Assert.That(def.GetProperty("id").GetString(), Is.EqualTo(PlainTable));
            Assert.That(Field(def, "surface"), Is.EqualTo(BaseSurface));
        });
    }

    [Test]
    public void ContentDef_ThatStyleWithTheDataModLoadedBesideIt_PrintsTheColourTheModPatchedIn()
    {
        var run = Run(["content", "def", "--id", PlainTable, BasePack, ModPack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Field(report.RootElement.GetProperty("def"), "surface"), Is.EqualTo(ModSurface));
        });
    }

    [Test]
    public void ContentDef_AWordingOfTheLookPack_PrintsTheTextItWordsAndItsLanguage()
    {
        var run = Run(["content", "def", "--id", PlainLine, BasePack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var def = report.RootElement.GetProperty("def");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(def.GetProperty("type").GetString(), Is.EqualTo("engine:ui-text"));
            Assert.That(Field(def, "language"), Is.EqualTo("en"));
            Assert.That(Field(def, "value"), Is.EqualTo("Test text one."));
        });
    }

    /// <summary>
    /// A field the data mod patched is printed with the mod's own pack, file and line, so an agent reading
    /// a style can see which pack set each of its values.
    /// </summary>
    [Test]
    public void ContentDef_AFieldTheDataModPatched_NamesTheModAsWhereThatValueCameFrom()
    {
        var run = Run(["content", "def", "--id", PlainTable, BasePack, ModPack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        var surface = Written(report.RootElement.GetProperty("def"), "surface");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(surface.GetProperty("pack").GetString(), Is.EqualTo("testpack.themes-mod"));
            Assert.That(surface.GetProperty("file").GetString(), Is.EqualTo("defs/themes.json"));
        });
    }

    [Test]
    public void ContentValidate_TheLookPackAndTheDataMod_LoadWithNoFault()
    {
        var run = Run(["content", "validate", BasePack, ModPack, "--json"]);

        using var report = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(
                report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    /// <summary>The value the verb printed for that field of the def, as it stands after the whole load.</summary>
    private static string Field(JsonElement def, string path) =>
        Written(def, path).GetProperty("value").GetString()!;

    /// <summary>Everything the verb printed about that field, its place among them.</summary>
    private static JsonElement Written(JsonElement def, string path) =>
        def.GetProperty("fields").GetProperty("shown").EnumerateArray()
            .Single(field => string.Equals(
                field.GetProperty("path").GetString(), path, StringComparison.Ordinal));

    private static (int ExitCode, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            arguments, output, error, TimeProvider.System, ModuleCatalog.OfTheEngine);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
