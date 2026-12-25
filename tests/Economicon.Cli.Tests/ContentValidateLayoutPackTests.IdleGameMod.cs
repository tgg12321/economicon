// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <content>
/// The layout packs of the idle game's own data mod, held apart from the rest because no file but a sample
/// data pack's own may name one (the rule Economicon.Quality.Tests holds every sample pack to), and this
/// file is named after it.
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
    ];
}
