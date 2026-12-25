// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// The keys a player moved the game's actions onto, over the table a host resolves every frame: a host built
/// with the run's registry keeps a rebinding and resolves the player's key, and a host built without one
/// refuses a rebinding rather than losing it (work/m7-idle-game/plan.json, T8).
/// </summary>
public partial class GameHostTests
{
    /// <summary>The action the pack beside these tests binds to W.</summary>
    private static NamespacedId Walk => new("testpack.bindings:walk");

    [Test]
    public void Bindings_OfAHostGivenThePlayersSettings_ResolveTheKeyThePlayerMovedAnActionOnto()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Warning);
        var settings = new PlayerSettings();
        using var host = ThePacksBindingsOf(log, settings);

        host.Bindings.Rebind(Walk, Key.K);

        Assert.That(host.Bindings.TryKey(Walk, out var key), Is.True);
        Assert.That(key, Is.EqualTo(Key.K), "the player's key, over the W the pack bound");
    }

    [Test]
    public void Bindings_OfAHostGivenNoPlayerSettings_RefuseARebindingSayingThereIsNowhereToKeepIt()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Warning);
        using var host = ThePacksBindingsOf(log, player: null);

        var refused = Assert.Throws<InvalidOperationException>(() => host.Bindings.Rebind(Walk, Key.K));

        Assert.That(refused!.Message, Does.Contain("player's settings"));
    }

    // A host over the binding pack committed beside these tests, with the player's registry or without one.
    private static GameHost ThePacksBindingsOf(JsonLinesLog log, PlayerSettings? player)
    {
        var host = new GameHost(
            log,
            new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame),
            8,
            8,
            playerSettings: player);
        using var packs = PackSet.Open([Path.Combine(AppContext.BaseDirectory, "bindings")]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new BindingsAlone()), new RuleValueCatalogue([]), host.Bindings.Load);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return host;
    }
}
