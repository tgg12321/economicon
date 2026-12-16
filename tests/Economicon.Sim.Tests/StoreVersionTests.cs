// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module gives its store a version through the public module API, so a save can record what version each
/// store's values were written at and a load can bring them up (design section 6). A store no module gave a
/// version is at version 1: the first version there is.
/// </summary>
public class StoreVersionTests
{
    private const string Ledger = "a:ledger";
    private const string Coins = "a:coins";

    [Test]
    public void StoreVersionAt_OfAStoreNoModuleGaveAVersion_Gives1()
    {
        using var host = new WorldHost();
        var world = host.Build([new StoresModule("a:bank", [Ledger], static _ => [])]);

        Assert.That(VersionOf(world, Ledger), Is.EqualTo(1));
    }

    [Test]
    public void StoreVersionAt_OfAStoreItsModuleGaveAVersion_GivesThatVersion()
    {
        using var host = new WorldHost();
        var world = host.Build(
            [new StoresModule("a:bank", [Ledger, Coins], static _ => [], versions: [(Ledger, 4)])]);

        Assert.That(VersionOf(world, Ledger), Is.EqualTo(4));
        Assert.That(VersionOf(world, Coins), Is.EqualTo(1));
    }

    [Test]
    public void StoreVersionAt_OutsideTheWorldsStores_ThrowsNamingTheRange()
    {
        using var host = new WorldHost();
        var world = host.Build([new StoresModule("a:bank", [Ledger], static _ => [])]);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.StoreVersionAt(world.StoreCount));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.StoreVersionAt(-1));
    }

    // The bug this catches: two modules, or one module twice, giving one store different versions, so which
    // version a save records depends on the order the registrations happened to be read in.
    [Test]
    public void Build_WithTwoVersionsForOneStore_FailsNamingTheStoreAndTheModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [new StoresModule("a:bank", [Ledger], static _ => [], versions: [(Ledger, 2), (Ledger, 3)])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain($"'{Ledger}'").And.Contain("'a:bank'").And.Contain("version"));
    }

    [Test]
    public void Build_WithAStoreVersionUnder1_FailsNamingTheStoreAndTheVersion()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [new StoresModule("a:bank", [Ledger], static _ => [], versions: [(Ledger, 0)])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain($"'{Ledger}'").And.Contain("'a:bank'").And.Contain("0"));
    }

    [Test]
    public void Build_WithAVersionForAStoreNoModuleRegistered_FailsNamingTheStoreAndTheModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new StrayVersionModule()]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain($"'{StrayVersionModule.Stray}'").And.Contain("'a:strays'"));
    }

    // The version of the store with this ID, found by the order the world holds its stores in, which is
    // what a save walks them by.
    private static int VersionOf(World world, string store)
    {
        for (var at = 0; at < world.StoreCount; at++)
        {
            if (world.GetStore(at).Id == new NamespacedId(store))
            {
                return world.StoreVersionAt(at);
            }
        }

        return -1;
    }

    // A module that gives a version to a store it never registered, which is the mistake a world refuses at
    // build.
    private sealed class StrayVersionModule : IModule
    {
        internal const string Stray = "a:stray";

        public NamespacedId Id => new("a:strays");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) =>
            builder.VersionStore(new TableStore(new NamespacedId(Stray), rowCount: 1, typeof(long)), version: 2);
    }
}
