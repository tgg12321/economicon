// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace IdleGame;

/// <summary>
/// The idle game's own content pack: where its files sit beside the binaries and what kinds of def they
/// hold. The game's content loads through the path a mod's does, so a mod may add a good, a recipe or a
/// workshop kind of its own and the game picks it up with no change here.
/// </summary>
public static class IdlePack
{
    /// <summary>The def type of a good the game makes, holds and sells.</summary>
    public static readonly NamespacedId GoodType = new("idle:good");

    /// <summary>The def type of a recipe: what a workshop takes, how long it works and what it makes.</summary>
    public static readonly NamespacedId RecipeType = new("idle:recipe");

    /// <summary>The def type of a kind of workshop: which recipe it runs and what it costs to buy.</summary>
    public static readonly NamespacedId WorkshopKindType = new("idle:workshop-kind");

    /// <summary>The def type of an upgrade: what buying it costs and what owning it changes.</summary>
    public static readonly NamespacedId UpgradeType = new("idle:upgrade");

    /// <summary>The def type of a restart: what a run must earn to take it and what it leaves behind.</summary>
    public static readonly NamespacedId RestartType = new("idle:restart");

    /// <summary>The folder the pack's files are copied to beside the binaries.</summary>
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "samples", "IdleGame", "pack");

    /// <summary>Declares the def types the pack's files are read against.</summary>
    public static void Register(DefTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Add<GoodDef>(GoodType, IdleDefs.Default);
        registry.Add<RecipeDef>(RecipeType, IdleDefs.Default);
        registry.Add<WorkshopKindDef>(WorkshopKindType, IdleDefs.Default);
        registry.Add<UpgradeDef>(UpgradeType, IdleDefs.Default);
        registry.Add<RestartDef>(RestartType, IdleDefs.Default);
    }
}
