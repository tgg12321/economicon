// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The game's own pack with the mod of it over them, through the verb a modder runs before he plays: the
/// readme's first command, answered by the shipped binary. What it has to say is that the load is sound, that
/// the defs were read rather than the manifests alone, that both packs sit in load order with the mod
/// following the game it depends on, and that neither of them carries any code
/// (work/m7-idle-mods/goal.md, "Data mod"). The screens the mod restyles are read the same way, which is how
/// an agent sees what a restyle did with no game and no window (.claude/rules/visibility.md).
/// </summary>
public class IdleGameModValidateTests
{
    /// <summary>The two packs in the order the verb has to report them: the game, then the mod over it.</summary>
    private static readonly string[] TheGameThenTheMod = ["idle", "idle.mod"];

    /// <summary>The four packs of the readme's second command, in the order the verb has to report them.</summary>
    private static readonly string[] TheGameAndItsScreensThenTheModsOverEach =
        ["idle", "idle.mod", "idle.screens", "idle.mod.screens"];

    /// <summary>The widget the mod gives its style class to, which is the table of goods on the market.</summary>
    private const string TheMarketsTable = "idle.screens:goods";

    /// <summary>The style the mod declares for that class, and the fill it puts behind the table's rows.</summary>
    private const string TheModsTableStyle = "idle.mod.screens:market-table";

    private const string TheModsRowFill = "#3b2a14";

    /// <summary>The class the mod's own styles are written for, and nothing else reads.</summary>
    private const string TheModsStyleClass = "market";

    /// <summary>
    /// The packs as they are published beside these tests, which is how a modder is handed them: every
    /// sample pack under one folder, so one command's packs are all read from the same copy.
    /// </summary>
    private static string SamplePack(params string[] under) =>
        Path.Combine([AppContext.BaseDirectory, "samplepacks", .. under]);

    /// <summary>What a game or a mod plays by, which sits in a pack folder inside its sample folder.</summary>
    private static string PackOf(string folder) => SamplePack(folder, "pack");

    /// <summary>The game's own screens pack, which is its sample folder itself.</summary>
    private static string TheGamesScreens => SamplePack("IdleGameScreens");

    /// <summary>The mod's screens pack, beside the pack that holds what it changes about the game's rules.</summary>
    private static string TheModsScreens => SamplePack("IdleGameMod", "screens");

    // The bug this catches: the shipped binary not knowing the idle game's def types, so a modder's own check
    // of his pack reports every def of it as one of a type nobody registered and exits with faults.
    [Test]
    public void ContentValidate_TheGamesPackAndTheModOverIt_ExitsZero_AndReadsBothPacksDefs()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["content", "validate", PackOf("IdleGame"), PackOf("IdleGameMod"), "--json"],
            output,
            error,
            TimeProvider.System,
            ModuleCatalog.OfTheEngine);

        using var report = JsonDocument.Parse(output.ToString());
        var packs = report.RootElement.GetProperty("packs").GetProperty("shown").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(packs.Select(pack => pack.GetProperty("id").GetString()), Is.EqualTo(TheGameThenTheMod));
            Assert.That(packs[1].GetProperty("reason").GetString(), Is.EqualTo("follows-dependency"));
            Assert.That(packs[1].GetProperty("follows").GetString(), Is.EqualTo("idle"));

            // Files alone, both of them: the game's content and the mod of it are reachable with no assembly
            // in either pack, which is the whole claim this mod is the example of.
            Assert.That(packs.Select(pack => pack.GetProperty("carriesCode").GetBoolean()), Is.All.False);
        });
    }

    // The readme's second command. The bug this catches: the mod's screens pack and the game's falling out of
    // step - a style written for a theme or a line worded for a text that is no longer there - which a modder
    // would otherwise meet as a screen drawn wrong rather than as a fault with its file and line.
    [Test]
    public void ContentValidate_TheGamesScreensAndTheModsOverThem_ExitsZeroAndReadsBothPacksDefs()
    {
        var run = Validate(
            [PackOf("IdleGame"), TheGamesScreens, PackOf("IdleGameMod"), TheModsScreens]);

        using var report = JsonDocument.Parse(run.Output);
        var packs = report.RootElement.GetProperty("packs").GetProperty("shown").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That((run.ExitCode, run.Error), Is.EqualTo((0, string.Empty)));
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True);
            Assert.That(
                packs.Select(pack => pack.GetProperty("id").GetString()),
                Is.EqualTo(TheGameAndItsScreensThenTheModsOverEach),
                "each mod behind the pack it changes");
            Assert.That(packs[^1].GetProperty("follows").GetString(), Is.EqualTo("idle.screens"));
            Assert.That(packs.Select(pack => pack.GetProperty("carriesCode").GetBoolean()), Is.All.False);
        });
    }

    // The bug this catches: the restyle coming apart - the widgets patched to carry the class while no style
    // of that class is declared any more, or the other way about - which leaves the screen drawn in the
    // game's own look with nothing reported.
    [Test]
    public void ContentDef_WithTheModsScreensOverTheGames_GivesTheMarketTheModsClassAndItsOwnFill()
    {
        var widget = DefOf(TheMarketsTable, [PackOf("IdleGame"), TheGamesScreens, TheModsScreens]);
        var style = DefOf(TheModsTableStyle, [PackOf("IdleGame"), TheGamesScreens, TheModsScreens]);

        Assert.Multiple(() =>
        {
            Assert.That(Field(widget, "styleClass"), Is.EqualTo(TheModsStyleClass));
            Assert.That(Field(style, "styleClass"), Is.EqualTo(TheModsStyleClass));
            Assert.That(Field(style, "theme"), Is.EqualTo("idle.screens:dusk"), "under the game's own theme");
            Assert.That(Field(style, "widget"), Is.EqualTo("engine:table"));
            Assert.That(Field(style, "surface"), Is.EqualTo(TheModsRowFill));
        });
    }

    // The other half of the claim: take the mod away and the game's own look is what is left, with no trace
    // of the class on the widget it was patched onto.
    [Test]
    public void ContentDef_OfTheMarketsTableWithTheModGone_CarriesNoStyleClassAtAll()
    {
        var widget = DefOf(TheMarketsTable, [PackOf("IdleGame"), TheGamesScreens]);

        Assert.That(
            widget.GetProperty("fields").GetProperty("shown").EnumerateArray()
                .Select(field => field.GetProperty("path").GetString()),
            Has.None.EqualTo("styleClass"));
    }

    /// <summary>The def of that ID as those packs leave it, with every field and where each came from.</summary>
    private static JsonElement DefOf(string id, string[] packs)
    {
        var run = Run(["content", "def", "--id", id, .. packs, "--json"]);
        using var report = JsonDocument.Parse(run.Output);
        Assert.That((run.ExitCode, run.Error), Is.EqualTo((0, string.Empty)));
        return report.RootElement.GetProperty("def").Clone();
    }

    /// <summary>What one field of a def holds, by the path the report writes it under.</summary>
    private static string Field(JsonElement def, string path)
    {
        foreach (var field in def.GetProperty("fields").GetProperty("shown").EnumerateArray())
        {
            if (string.Equals(field.GetProperty("path").GetString(), path, StringComparison.Ordinal))
            {
                return field.GetProperty("value").GetString()!;
            }
        }

        Assert.Fail($"the def holds no field called '{path}'");
        return string.Empty;
    }

    private static (int ExitCode, string Output, string Error) Validate(string[] packs) =>
        Run(["content", "validate", .. packs, "--json"]);

    private static (int ExitCode, string Output, string Error) Run(string[] line)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(line, output, error, TimeProvider.System, ModuleCatalog.OfTheEngine);
        return (exitCode, output.ToString(), error.ToString());
    }
}
