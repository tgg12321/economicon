// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Render;
using Economicon.Mods;
using Economicon.Sim;
using IdleGame.Presentation;

namespace IdleGame.Run;

/// <summary>
/// Everything the run's packs said, read once on the thread that opened them: what the world is built from,
/// what a frame draws the yard with, what the screens are read, styled and worded out of, the fingerprint of
/// the lot, and whatever code the packs carried. Reading packs and font files is heavy one-off work and
/// never belongs on the thread that draws (design section 4.2), so it all happens in one place and is
/// handed on as this.
/// </summary>
internal sealed record GameContent
{
    /// <summary>The defs the world and the screens are built from.</summary>
    public required DefDatabase Defs { get; init; }

    /// <summary>The rule values the world is built with.</summary>
    public required CompiledRules Rules { get; init; }

    /// <summary>The material defs a frame draws the yard's workshops with.</summary>
    public required PackMaterials Materials { get; init; }

    /// <summary>Everything the screens are read, styled, worded and drawn from.</summary>
    public required ScreenLook Look { get; init; }

    /// <summary>
    /// What this content is, which a save of this game records so a load can say what it was saved with and
    /// which packs and assemblies it needs.
    /// </summary>
    public required ContentFingerprint Fingerprint { get; init; }

    /// <summary>
    /// The modules the world is built with: the game's own first, then one for each the packs' code brought,
    /// in the packs' resolved load order.
    /// </summary>
    public required ImmutableArray<IModule> Modules { get; init; }

    /// <summary>
    /// The screens the packs' code brought, which the world's publications are subscribed to and which take
    /// the newest publication once a frame.
    /// </summary>
    public required ImmutableArray<IPackScreens> Screens { get; init; }

    /// <summary>
    /// The same screens as the game's own screens take them: the view model each pack registered, and new
    /// bindings of it for each opening of one of that pack's screens.
    /// </summary>
    public required ImmutableArray<ScreensOfAPack> ScreenBindings { get; init; }
}
