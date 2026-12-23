// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The game's own pack with the mod of it over them, through the verb a modder runs before he plays: the
/// readme's first command, answered by the shipped binary. What it has to say is that the load is sound, that
/// the defs were read rather than the manifests alone, that both packs sit in load order with the mod
/// following the game it depends on, and that neither of them carries any code
/// (work/m7-idle-mods/goal.md, "Data mod").
/// </summary>
public class IdleGameModValidateTests
{
    /// <summary>The two packs in the order the verb has to report them: the game, then the mod over it.</summary>
    private static readonly string[] TheGameThenTheMod = ["idle", "idle.mod"];

    /// <summary>The packs as they are published beside the binary, which is how a modder is handed them.</summary>
    private static string PackOf(string folder) =>
        Path.Combine(AppContext.BaseDirectory, "samples", folder, "pack");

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
}
