// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Content;
using Economicon.Sim;

using NUnit.Framework;

using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// The reloads the engine will not make: a candidate that adds or removes a def ID, one that changes what a
/// world reads only when it is built (its settings or a tunable's default), and any reload in a session of
/// more than one peer. Each is refused in the shape a failed load is reported in, and the world goes on
/// ticking on the content it loaded.
/// </summary>
public class ReloadRefusalTests
{
    private const string Pack = "base";
    private const string AddedFile = "defs/extra.json";
    private const string AddedId = "sample:thing-003";

    // A def file an editor could add beside the pack's own: one more thing of the type the base pack brings.
    private const string AddedThing = """
        [
          {
            "type": "sample:thing",
            "id": "sample:thing-003",
            "count": 3,
            "rate": 0.5,
            "enabled": true,
            "label": "thing three",
            "needs": "sample:thing-001",
            "steps": [],
            "measure": { "weight": 0.5, "limit": 2 }
          }
        ]
        """;

    // What the watching module reads on each of two ticks while a refused reload comes and goes: the count
    // the base pack's first thing carries, which is the world still being on the content it loaded.
    private static readonly long[] TheOldCountTwice = [1, 1];

    [Test]
    public void Begin_WithACandidateThatAddsADefId_RefusesItAndLeavesTheWorldOnTheContentItLoaded()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var loaded = LoadedContent.Of(folder.PathOf(Pack));
        var counts = new List<long>();
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule(), new WatchingModule(counts));
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background, loaded.Defs);
        host.World.Advance();

        folder.Write($"{Pack}/{AddedFile}", AddedThing);
        preparation.Begin(new PackEdit(Pack, [AddedFile]), peers: 1);
        background.ReleaseOne();
        host.World.Advance();

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(attempt!.Result, Is.EqualTo(ReloadAttemptResult.Refused));
            Assert.That(ReasonsOf(attempt), Is.EqualTo(new[] { ContentReloads.DefsAdded }));
            Assert.That(attempt.Refusals[0].Ids, Is.EqualTo(ImmutableArray.Create(AddedId)));
            Assert.That(attempt.Refusals[0].Message, Does.Contain(AddedId));
            Assert.That(attempt.Candidate, Is.Null, "a refused reload still offered a database to swap in");
            Assert.That(attempt.Errors, Is.Empty, "a refusal is not a fault in the content");
            Assert.That(counts, Is.EqualTo(TheOldCountTwice), "the world read content it had not loaded");
            Assert.That(host.World.Reloads, Is.Zero);
        });
    }

    private static string[] ReasonsOf(ReloadAttempt attempt) =>
        [.. attempt.Refusals.Select(refusal => refusal.Reason.ToString())];

    private static ReloadPreparation PreparationOver(
        WatchFolder folder, HeldBackground background, DefDatabase inUse)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        return ReloadPreparation.Of(
            [folder.PathOf(Pack)],
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            inUse,
            background.Hold,
            WorldSettingsDef.Check);
    }
}
