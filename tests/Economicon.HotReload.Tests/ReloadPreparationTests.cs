// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Content;
using Economicon.Sim;
using Economicon.Testing;

using NUnit.Framework;

using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// Preparing a reload candidate from a coalesced edit: the load runs off the caller's thread, through the
/// same loader an initial load uses, and the newest edit wins when two overlap.
/// </summary>
public class ReloadPreparationTests
{
    private const string Pack = "base";

    // Long enough for a small pack to load on a busy PC, short enough that a wedged load still fails the run.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    // Where SpinUntil's predicate leaves what it took: a local cannot be assigned from inside a lambda's out.
    private ReloadAttempt? _taken;

    [Test]
    public void Begin_WithAnEditOverGoodContent_PreparesACandidateCarryingItsFingerprint()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background);

        preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
        background.ReleaseOne();

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(attempt!.Result, Is.EqualTo(ReloadAttemptResult.Prepared), Because(attempt));
            Assert.That(attempt.Number, Is.EqualTo(1));
            Assert.That(attempt.Errors, Is.Empty);
            Assert.That(attempt.Candidate, Is.Not.Null);
            Assert.That(attempt.Candidate!.Fingerprint.Value, Is.Not.Zero);
            Assert.That(attempt.Candidate.Defs.Count, Is.GreaterThan(0));
        });
    }

    [Test]
    public void Begin_WhileTheWorldTicks_RunsNoLoadOnTheCallingThread()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background);
        using var host = new TickingWorld();

        preparation.Begin(new PackEdit(Pack, []), peers: 1);
        var takenWhilePreparing = preparation.TryTakeAttempt(out _);
        host.World.Advance();
        host.World.Advance();
        host.World.Advance();
        background.ReleaseOne();

        Assert.Multiple(() =>
        {
            Assert.That(takenWhilePreparing, Is.False, "Begin loaded the content on the calling thread.");
            Assert.That(host.World.Tick, Is.EqualTo(3), "The world could not tick while a candidate prepared.");
            Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
            Assert.That(attempt!.Result, Is.EqualTo(ReloadAttemptResult.Prepared));
        });
    }

    [Test]
    public void Begin_WithBrokenContent_PreparesNoCandidateAndReportsWhereItIsBroken()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background);

        // Broken after the preparation is over a pack that loaded: a host reloads content it is running on.
        folder.Write($"{Pack}/defs/things.json", """{ "things": [ { "id": "sample:broken", "nope": 1 } ] }""");
        preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
        background.ReleaseOne();

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(attempt!.Result, Is.EqualTo(ReloadAttemptResult.Failed));
            Assert.That(attempt.Candidate, Is.Null);
            Assert.That(attempt.Errors, Is.Not.Empty);
            Assert.That(attempt.Errors[0].Where.Pack, Is.EqualTo("sample"));
            Assert.That(attempt.Errors[0].Where.Path, Is.EqualTo("defs/things.json"));
            Assert.That(attempt.Errors[0].Where.Line, Is.GreaterThan(0));
        });
    }

    [Test]
    public void Begin_WithAnEditWhileACandidatePrepares_SupersedesTheOneInFlight()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background);

        preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
        preparation.Begin(new PackEdit(Pack, ["defs/groups.json"]), peers: 1);
        background.ReleaseOne();
        background.ReleaseOne();

        Assert.Multiple(() =>
        {
            Assert.That(preparation.TryTakeAttempt(out var first), Is.True);
            Assert.That(first!.Number, Is.EqualTo(1));
            Assert.That(first.Result, Is.EqualTo(ReloadAttemptResult.Superseded));
            Assert.That(first.Candidate, Is.Null, "A superseded attempt describes content no longer on disk.");
            Assert.That(preparation.TryTakeAttempt(out var second), Is.True);
            Assert.That(second!.Number, Is.EqualTo(2));
            Assert.That(second.Result, Is.EqualTo(ReloadAttemptResult.Prepared));
            Assert.That(second.Edit.Files, Is.EqualTo(ImmutableArray.Create("defs/groups.json")));
        });
    }

    [Test]
    public void Begin_WithTwoEditsWhileACandidatePrepares_PreparesThemAsOne()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background);

        preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
        preparation.Begin(new PackEdit(Pack, ["defs/groups.json"]), peers: 1);
        preparation.Begin(new PackEdit(Pack, ["defs/variants.json"]), peers: 1);
        background.ReleaseOne();
        background.ReleaseOne();

        Assert.That(background.Waiting, Is.Zero, "The two edits that arrived while preparing were not one.");
        Assert.Multiple(() =>
        {
            Assert.That(preparation.TryTakeAttempt(out var first), Is.True);
            Assert.That(first!.Result, Is.EqualTo(ReloadAttemptResult.Superseded));
            Assert.That(preparation.TryTakeAttempt(out var second), Is.True);
            Assert.That(second!.Number, Is.EqualTo(2));
            Assert.That(
                second.Edit.Files,
                Is.EqualTo(ImmutableArray.Create("defs/groups.json", "defs/variants.json")));
            Assert.That(preparation.TryTakeAttempt(out _), Is.False);
        });
    }

    [Test]
    public void Begin_WithADefFileHeldOpen_FailsTheAttemptAndStillPreparesTheNextEdit()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background);

        using (new FileStream(
            System.IO.Path.Combine(folder.PathOf(Pack), "defs", "things.json"),
            FileMode.Open,
            FileAccess.Write,
            FileShare.None))
        {
            preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
            background.ReleaseOne();
        }

        Assert.Multiple(() =>
        {
            Assert.That(preparation.TryTakeAttempt(out var held), Is.True);
            Assert.That(held!.Result, Is.EqualTo(ReloadAttemptResult.Failed));
            Assert.That(
                held.Errors.Select(error => error.Kind),
                Does.Contain(ContentErrorKind.FileUnreadable),
                Because(held));
        });

        // The one that matters: a failed read must not leave preparation thinking a load is still running.
        preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
        background.ReleaseOne();

        Assert.That(preparation.TryTakeAttempt(out var after), Is.True);
        Assert.That(after!.Result, Is.EqualTo(ReloadAttemptResult.Prepared), Because(after));
    }

    [Test]
    public void Begin_OnTheThreadPool_PreparesACandidateWithoutTheCallerWaiting()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        var inUse = LoadedContent.Of(folder.PathOf(Pack));
        // The overload a host uses, with no test seam: the work really goes to the thread pool.
        var preparation = ReloadPreparation.Of(
            [folder.PathOf(Pack)],
            [],
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            inUse.Defs,
            inUse.Rules,
            WorldSettingsDef.Check);

        preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
        var finished = SpinWait.SpinUntil(() => preparation.TryTakeAttempt(out _taken), Patience);

        Assert.That(finished, Is.True, "no attempt finished on the thread pool");
        Assert.That(_taken!.Result, Is.EqualTo(ReloadAttemptResult.Prepared), Because(_taken));
        Assert.That(_taken.Candidate!.Fingerprint.Value, Is.Not.Zero);
    }

    [Test]
    public void Begin_OverTheFoldersAHostLoaded_GivesTheFingerprintAnInitialLoadOfThemGives()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = PreparationOver(folder, background);
        var initial = InitialLoadOf(folder);

        preparation.Begin(new PackEdit(Pack, []), peers: 1);
        background.ReleaseOne();

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True);
        Assert.That(
            attempt!.Candidate!.Fingerprint.ReasonItDiffersFrom(initial),
            Is.Null,
            "a prepared candidate does not match what loading the same folders from scratch gives");
    }

    [Test]
    public void TryTakeAttempt_WithNothingBegun_TakesNothing()
    {
        using var folder = WatchFolder.Create();
        var preparation = PreparationOver(folder, new HeldBackground(), (DefDatabase.None(), CompiledRules.None()));

        Assert.That(preparation.TryTakeAttempt(out var attempt), Is.False);
        Assert.That(attempt, Is.Null);
    }

    private static string Because(ReloadAttempt attempt) => string.Join("; ", attempt.Errors);

    // The composition a host's initial load uses (Economicon.Cli's ScenarioContent): the same folders, no
    // player order, the same registries and the same staged check. T6 wires the CLI itself to this layer.
    private static ContentFingerprint InitialLoadOf(WatchFolder folder)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        var defTypes = ModuleDefTypes.Of(modules);
        using var packs = PackSet.Open([folder.PathOf(Pack)]);
        var load = ContentLoad.Of(packs, defTypes, ModuleRuleValues.Of(modules), WorldSettingsDef.Check);

        Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors));
        return ContentFingerprint.Of(load, packs, defTypes, Fingerprinted(modules), []);
    }

    private static FingerprintedModule[] Fingerprinted(IReadOnlyList<IModule> modules) =>
        [.. modules.Select(module => new FingerprintedModule(module.Id, module.Version))];

    internal static ReloadPreparation PreparationOver(
        WatchFolder folder, HeldBackground background, (DefDatabase Defs, CompiledRules Rules)? inUse = null)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        var content = inUse ?? LoadedContent.Of(folder.PathOf(Pack));
        return ReloadPreparation.Of(
            [folder.PathOf(Pack)],
            [],
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            content.Defs,
            content.Rules,
            background.Hold,
            WorldSettingsDef.Check);
    }
}
