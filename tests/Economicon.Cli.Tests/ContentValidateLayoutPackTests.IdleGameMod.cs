// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <content>
/// The layout packs of the idle game's own mods, held apart from the rest because no file but a sample data
/// pack's own may name one (the rule Economicon.Quality.Tests holds every sample pack to), and this file is
/// named after them.
/// </content>
public partial class ContentValidateLayoutPackTests
{
    /// <summary>
    /// The mod's screens pack: it declares no screen of its own and patches the widgets of one of the game's
    /// to carry a style class, so what the tool lists is the game's five screens again. It is read with the
    /// game's own packs and without the pack that changes what the game plays by, which its styles and its
    /// wordings need nothing of.
    /// </summary>
    private static LayoutPack[] TheLayoutPacksOfASamplesOwnMods() =>
    [
        new(
            "samplepacks/IdleGameMod/screens",
            ["samplepacks/IdleGame/pack", "samplepacks/IdleGameScreens", "samplepacks/IdleGameMod/screens"],
            Ok,
            [
                "idle.screens:market", "idle.screens:settings", "idle.screens:upgrades",
                "idle.screens:workshops", "idle.screens:yard",
            ],
            Fault: null),

        // The C# mod's pack, which carries a screen of its own and the two assemblies the mod's build lays
        // under it. As committed it holds neither: a pack that names an assembly it has not got is refused
        // where it is read, before a screen of it is published at all. What the tool makes of the pack the
        // build laid out, its own screen among them, is in IdleGameCodeModBuildTests, which builds the mod.
        new(
            "samplepacks/IdleGameCodeMod.Screens/pack",
            ["samplepacks/IdleGame/pack", "samplepacks/IdleGameScreens", "samplepacks/IdleGameCodeMod.Screens/pack"],
            ContentFaults,
            [],
            "file-not-in-pack"),
    ];
}
