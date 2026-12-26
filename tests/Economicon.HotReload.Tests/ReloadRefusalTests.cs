// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

using Economicon.Content;
using Economicon.Sim;
using Economicon.Testing;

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
    private const string WorldFile = "defs/world.json";
    private const string ThingsFile = "defs/things.json";
    private const string AddedId = "sample:thing-003";

    // What the watching module reads on each of two ticks while a refused reload comes and goes: the count
    // the base pack's first thing carries, which is the world still being on the content it loaded.
    private static readonly long[] TheOldCountTwice = [1, 1];

    [Test]
    public void Begin_WithACandidateThatAddsADefId_RefusesItAndLeavesTheWorldOnTheContentItLoaded()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);

        var refused = Refusing(folder, () => folder.Write($"{Pack}/{AddedFile}", Things(3, 1)), AddedFile);

        Assert.Multiple(() =>
        {
            Assert.That(ReasonsOf(refused.Attempt), Is.EqualTo(new[] { ContentReloads.DefsAdded }));
            Assert.That(refused.Attempt.Refusals[0].Ids, Is.EqualTo(ImmutableArray.Create(AddedId)));
            Assert.That(refused.Attempt.Refusals[0].Message, Does.Contain(AddedId));
            Assert.That(refused.Counts, Is.EqualTo(TheOldCountTwice), "the world read content it had not loaded");
            Assert.That(refused.Reloads, Is.Zero);
        });
    }

    [Test]
    public void Begin_WithACandidateThatRemovesADefId_RefusesItAndLeavesTheWorldOnTheContentItLoaded()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        folder.Write($"{Pack}/{AddedFile}", Things(3, 1));

        var refused = Refusing(folder, () => File.Delete(folder.PathOf($"{Pack}/{AddedFile}")), AddedFile);

        Assert.Multiple(() =>
        {
            Assert.That(ReasonsOf(refused.Attempt), Is.EqualTo(new[] { ContentReloads.DefsRemoved }));
            Assert.That(refused.Attempt.Refusals[0].Ids, Is.EqualTo(ImmutableArray.Create(AddedId)));
            Assert.That(refused.Attempt.Refusals[0].Message, Does.Contain(AddedId));
            Assert.That(refused.Counts, Is.EqualTo(TheOldCountTwice), "the world read content it had not loaded");
            Assert.That(refused.Reloads, Is.Zero);
        });
    }

    [Test]
    public void Begin_WithACandidateThatChangesAWorldSetting_RefusesItAndNamesTheFieldThatChanged()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);

        var refused = Refusing(
            folder, () => Rewrite(folder, WorldFile, "\"chunkSize\": 64", "\"chunkSize\": 32"), WorldFile);

        Assert.Multiple(() =>
        {
            Assert.That(ReasonsOf(refused.Attempt), Is.EqualTo(new[] { ContentReloads.WorldSettingsChanged }));
            Assert.That(
                refused.Attempt.Refusals[0].Ids, Is.EqualTo(ImmutableArray.Create("sample:world.chunkSize")));
            Assert.That(refused.Attempt.Refusals[0].Message, Does.Contain("sample:world.chunkSize"));
            Assert.That(refused.Counts, Is.EqualTo(TheOldCountTwice), "the world read content it had not loaded");
            Assert.That(refused.Reloads, Is.Zero);
        });
    }

    [Test]
    public void Begin_WithACandidateThatChangesATunableDefault_RefusesItAndNamesTheTunable()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);

        var refused = Refusing(
            folder, () => Rewrite(folder, WorldFile, "\"value\": 11", "\"value\": 13"), WorldFile);

        Assert.Multiple(() =>
        {
            Assert.That(ReasonsOf(refused.Attempt), Is.EqualTo(new[] { ContentReloads.TunableDefaultChanged }));
            Assert.That(
                refused.Attempt.Refusals[0].Ids,
                Is.EqualTo(ImmutableArray.Create("sample:autosave-fill-step-default.value")));
            Assert.That(refused.Attempt.Refusals[0].Message, Does.Contain("engine:autosave-fill-step"));
            Assert.That(refused.Counts, Is.EqualTo(TheOldCountTwice), "the world read content it had not loaded");
            Assert.That(refused.Reloads, Is.Zero);
        });
    }

    [Test]
    public void Begin_WithACandidateThatRewritesARule_RefusesItAndNamesTheFieldTheRuleIsWrittenOn()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);

        var refused = Refusing(
            folder,
            () => Rewrite(folder, ThingsFile, "self.rate * 2.0", "self.rate * 3.0"),
            ThingsFile);

        Assert.Multiple(() =>
        {
            Assert.That(ReasonsOf(refused.Attempt), Is.EqualTo(new[] { ContentReloads.RulesChanged }));
            Assert.That(
                refused.Attempt.Refusals[0].Ids, Is.EqualTo(ImmutableArray.Create("sample:thing-001.output")));
            Assert.That(refused.Attempt.Refusals[0].Message, Does.Contain("sample:thing-001.output"));
            Assert.That(refused.Counts, Is.EqualTo(TheOldCountTwice), "the world read content it had not loaded");
            Assert.That(refused.Reloads, Is.Zero);
        });
    }

    [Test]
    public void Begin_WithACandidateThatOnlyRespacesARule_PreparesIt()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);

        var attempted = Attempting(
            folder,
            () => Rewrite(folder, ThingsFile, "self.rate * 2.0 +", "self.rate*2.0   +"),
            ThingsFile);

        Assert.Multiple(() =>
        {
            Assert.That(attempted.Attempt.Refusals, Is.Empty, "a rule that compiles the same was called a change");
            Assert.That(attempted.Attempt.Result, Is.EqualTo(ReloadAttemptResult.Prepared));
        });
    }

    [Test]
    public void Begin_WithACandidateThatAddsMoreDefIdsThanARefusalNames_NamesTheFirstOnesAndCountsTheRest()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);

        var refused = Refusing(folder, () => folder.Write($"{Pack}/{AddedFile}", Things(3, 12)), AddedFile);

        Assert.Multiple(() =>
        {
            Assert.That(ReasonsOf(refused.Attempt), Is.EqualTo(new[] { ContentReloads.DefsAdded }));
            Assert.That(refused.Attempt.Refusals[0].Ids, Has.Length.EqualTo(ReloadLimits.MostIdsNamed));
            Assert.That(refused.Attempt.Refusals[0].Message, Does.Contain("12 def IDs"));
            Assert.That(refused.Attempt.Refusals[0].Message, Does.Contain("and 2 more"));
        });
    }

    [Test]
    public void Begin_InASessionOfSeveralPeers_RefusesWithoutReadingTheContent()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var loaded = LoadedContent.Of(folder.PathOf(Pack));
        var counts = new List<long>();
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule(), new WatchingModule(counts));
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background, loaded.Defs, loaded.Rules);
        host.World.Advance();

        folder.Write($"{Pack}/{AddedFile}", Things(3, 1));
        preparation.Begin(new PackEdit(Pack, [AddedFile]), peers: 2);
        host.World.Advance();

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(attempt!.Result, Is.EqualTo(ReloadAttemptResult.Refused));
            Assert.That(ReasonsOf(attempt), Is.EqualTo(new[] { ContentReloads.SeveralPeers }));
            Assert.That(attempt.Refusals[0].Ids, Is.Empty);
            Assert.That(attempt.Refusals[0].Message, Does.Contain("2 peers"));
            Assert.That(attempt.Candidate, Is.Null, "a refused reload still offered a database to swap in");
            Assert.That(background.Waiting, Is.Zero, "the content was read for a session that cannot reload");
            Assert.That(counts, Is.EqualTo(TheOldCountTwice), "the world read content it had not loaded");
            Assert.That(host.World.Reloads, Is.Zero);
        });
    }

    /// <summary>
    /// One refused reload end to end: a world on the pack as it stands, then <paramref name="edit"/> to the
    /// pack, the candidate read in the background and a second tick, so every case asserts on the same
    /// attempt and on what the world read while that attempt was waiting.
    /// </summary>
    private static Attempted Refusing(WatchFolder folder, Action edit, string editedFile)
    {
        var attempted = Attempting(folder, edit, editedFile);
        Assert.Multiple(() =>
        {
            Assert.That(attempted.Attempt.Result, Is.EqualTo(ReloadAttemptResult.Refused));
            Assert.That(
                attempted.Attempt.Candidate, Is.Null, "a refused reload still offered a database to swap in");
            Assert.That(attempted.Attempt.Errors, Is.Empty, "a refusal is not a fault in the content");
            Assert.That(attempted.Attempt.Refusals, Is.Not.Empty);
        });

        return attempted;
    }

    /// <summary>The same run without a verdict, for the case that asserts a candidate was not refused.</summary>
    private static Attempted Attempting(WatchFolder folder, Action edit, string editedFile)
    {
        var loaded = LoadedContent.Of(folder.PathOf(Pack));
        var counts = new List<long>();
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule(), new WatchingModule(counts));
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background, loaded.Defs, loaded.Rules);
        host.World.Advance();

        edit();
        preparation.Begin(new PackEdit(Pack, [editedFile]), peers: 1);
        background.ReleaseOne();
        host.World.Advance();

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
        return new Attempted(attempt!, counts, host.World.Reloads);
    }

    /// <summary>A def file an editor could add beside the pack's own: more things of the base pack's type.</summary>
    private static string Things(int first, int count) =>
        $"[{string.Join(',', Enumerable.Range(first, count).Select(Thing))}]";

    private static string Thing(int number) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $$"""
              {
                "type": "sample:thing",
                "id": "sample:thing-{{number:000}}",
                "count": {{number}},
                "rate": 0.5,
                "enabled": true,
                "label": "thing {{number}}",
                "needs": "sample:thing-001",
                "steps": [],
                "measure": { "weight": 0.5, "limit": 2 }
              }
              """);

    /// <summary>Edits one value of a file the pack already has, the way a modder changes a number.</summary>
    private static void Rewrite(WatchFolder folder, string file, string was, string now)
    {
        var path = folder.PathOf($"{Pack}/{file}");
        var text = File.ReadAllText(path);
        Assert.That(text, Does.Contain(was), $"'{file}' no longer holds the value this test edits");
        File.WriteAllText(path, text.Replace(was, now, StringComparison.Ordinal));
    }

    private static string[] ReasonsOf(ReloadAttempt attempt) =>
        [.. attempt.Refusals.Select(refusal => refusal.Reason.ToString())];

    private static ReloadPreparation PreparationOver(
        WatchFolder folder, HeldBackground background, DefDatabase inUse, CompiledRules rulesInUse)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        return ReloadPreparation.Of(
            [folder.PathOf(Pack)],
            [],
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            inUse,
            rulesInUse,
            background.Hold,
            WorldSettingsDef.Check);
    }

    private sealed record Attempted(ReloadAttempt Attempt, IReadOnlyList<long> Counts, long Reloads);
}
