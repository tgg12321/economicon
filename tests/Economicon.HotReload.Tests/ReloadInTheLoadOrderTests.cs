// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Content;
using Economicon.Sim;
using Economicon.Testing;

using NUnit.Framework;

using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// A reload of packs a host read in an order of its own. A game hands the loader the order its packs load in
/// (the base game first, then whatever was added beside it), which is not the order their IDs sort in. Read
/// in any other order, the same files put every def in another slot, and the engine refuses a candidate that
/// moved one: so a preparation reads its candidate in the order it was told, and an edit to a value in those
/// packs prepares instead of being refused.
/// </summary>
public class ReloadInTheLoadOrderTests
{
    private const string BaseFolder = "base";
    private const string ExtraFolder = "extra";
    private const string BasePackId = "sample";
    private const string ThingsFile = "defs/things.json";

    // A pack added beside the base pack whose ID sorts before it, so the order the host loads in and the
    // order the IDs sort in give its def different slots.
    private const string ExtraPackId = "aaa.extra";

    // The value the test edits in the base pack's first thing, as a modder changes a number.
    private const string TheCountInTheFile = "\"count\": 1,";
    private const string TheEditedCount = "\"count\": 7,";

    // The order the host read its packs in: its own first, the one added beside it after.
    private static readonly ImmutableArray<string> TheHostsOrder = [BasePackId, ExtraPackId];

    [Test]
    public void Begin_WithAnEditOfPacksAHostReadInItsOwnOrder_PreparesTheCandidateRatherThanRefusingIt()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(BaseFolder, BasePack.Folder);
        TheExtraPackIn(folder);
        var loaded = TheContentOf(folder);
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule());
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background, loaded.Defs, loaded.Rules);
        host.World.Advance();

        Rewrite(folder, $"{BaseFolder}/{ThingsFile}", TheCountInTheFile, TheEditedCount);
        preparation.Begin(new PackEdit(BasePackId, [ThingsFile]), peers: 1);
        background.ReleaseOne();

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(
                attempt!.Refusals,
                Is.Empty,
                string.Join("; ", attempt.Refusals.Select(refusal => refusal.Message)));
            Assert.That(attempt.Errors, Is.Empty, string.Join("; ", attempt.Errors));
            Assert.That(attempt.Result, Is.EqualTo(ReloadAttemptResult.Prepared));
            Assert.That(attempt.Candidate, Is.Not.Null);
        });
    }

    /// <summary>A pack of one def beside the base pack, written by hand as the smallest pack there is.</summary>
    private static void TheExtraPackIn(WatchFolder folder)
    {
        folder.Write(
            $"{ExtraFolder}/pack.json",
            $$"""{ "id": "{{ExtraPackId}}", "version": "1.0.0", "gameVersions": "(,)" }""");
        folder.Write(
            $"{ExtraFolder}/{ThingsFile}",
            $$"""
              [
                {
                  "type": "sample:thing",
                  "id": "{{ExtraPackId}}:thing-001",
                  "count": 4,
                  "rate": 0.5,
                  "enabled": true,
                  "label": "the added thing",
                  "needs": "sample:thing-001",
                  "steps": [],
                  "measure": { "weight": 0.5, "limit": 2 }
                }
              ]
              """);
    }

    /// <summary>What the host has in use: both folders, read in the order the host asked for.</summary>
    private static (DefDatabase Defs, CompiledRules Rules) TheContentOf(WatchFolder folder)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        using var packs = PackSet.Open(FoldersOf(folder), playerOrder: TheHostsOrder);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), WorldSettingsDef.Check);

        Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors));
        return (load.Database!, load.Rules);
    }

    private static ReloadPreparation PreparationOver(
        WatchFolder folder, HeldBackground background, DefDatabase inUse, CompiledRules rulesInUse)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        return ReloadPreparation.Of(
            FoldersOf(folder),
            TheHostsOrder,
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            inUse,
            rulesInUse,
            background.Hold,
            WorldSettingsDef.Check);
    }

    private static ImmutableArray<string> FoldersOf(WatchFolder folder) =>
        [folder.PathOf(BaseFolder), folder.PathOf(ExtraFolder)];

    private static void Rewrite(WatchFolder folder, string file, string was, string now)
    {
        var path = folder.PathOf(file);
        var text = File.ReadAllText(path);
        Assert.That(text, Does.Contain(was), $"'{file}' no longer holds the value this test edits");
        File.WriteAllText(path, text.Replace(was, now, StringComparison.Ordinal));
    }
}
