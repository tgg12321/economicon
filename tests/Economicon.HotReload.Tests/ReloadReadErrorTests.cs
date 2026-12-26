// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.IO.Compression;

using Economicon.Content;
using Economicon.Sim;
using Economicon.Testing;

using NUnit.Framework;

using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// A read that fails outside the content's own faults: the file system refusing a pack another process
/// holds, and a staged check that throws. Each ends the attempt the way broken content ends one, with a
/// reason the host can report, and leaves the preparation ready for the next edit instead of loading for the
/// rest of the run.
/// </summary>
public class ReloadReadErrorTests
{
    private const string Pack = "base";
    private const string ThingsFile = "defs/things.json";

    [Test]
    public void Begin_WithAPackAnotherProcessHolds_FailsTheAttemptAndStillPreparesTheNextEdit()
    {
        using var folder = WatchFolder.Create();
        var archive = ArchiveOfTheBasePack(folder);
        var loaded = LoadedContent.Of(archive);
        var background = new HeldBackground();
        var preparation = PreparationOver(archive, background, loaded);

        ReloadAttempt? held;
        using (File.Open(archive, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            preparation.Begin(new PackEdit(Pack, [ThingsFile]), peers: 1);
            background.ReleaseOne();
            Assert.That(preparation.TryTakeAttempt(out held), Is.True, "the held read finished no attempt");
        }

        preparation.Begin(new PackEdit(Pack, [ThingsFile]), peers: 1);
        background.ReleaseOne();

        Assert.Multiple(() =>
        {
            Assert.That(held!.Result, Is.EqualTo(ReloadAttemptResult.Failed));
            Assert.That(held.Candidate, Is.Null);
            Assert.That(held.Errors, Has.Length.EqualTo(1));
            Assert.That(held.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
            Assert.That(held.Errors[0].Stage, Is.EqualTo(ContentStage.Reading));
            Assert.That(held.Errors[0].Where.Pack, Is.EqualTo(Pack));
            Assert.That(held.Errors[0].Message, Does.Contain(Path.GetFileName(archive)));
            Assert.That(preparation.TryTakeAttempt(out var next), Is.True, "reload was wedged by the refusal");
            Assert.That(next!.Result, Is.EqualTo(ReloadAttemptResult.Prepared), Because(next));
            Assert.That(next.Candidate, Is.Not.Null);
        });
    }

    [Test]
    public void Begin_WithAStagedCheckThatThrows_FailsTheAttemptWithoutThrowingIntoTheHost()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var loaded = LoadedContent.Of(folder.PathOf(Pack));
        var background = new HeldBackground();
        using var host = new TickingWorld(
            loaded.Defs, loaded.Rules, new SampleModule(), new EngineDefsModule());
        var preparation = PreparationOver(folder.PathOf(Pack), background, loaded, ThrowingCheck);

        preparation.Begin(new PackEdit(Pack, [ThingsFile]), peers: 1);
        background.ReleaseOne();
        host.World.Advance();
        host.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(host.World.Tick, Is.EqualTo(2), "the world could not tick after a read threw");
            Assert.That(preparation.TryTakeAttempt(out var attempt), Is.True, "a read that threw left no attempt");
            Assert.That(attempt!.Result, Is.EqualTo(ReloadAttemptResult.Failed));
            Assert.That(attempt.Candidate, Is.Null);
            Assert.That(attempt.Errors, Has.Length.EqualTo(1));
            Assert.That(attempt.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
            Assert.That(attempt.Errors[0].Where.Pack, Is.EqualTo(Pack));
            Assert.That(attempt.Errors[0].Message, Does.Contain(CheckGaveUp));
        });
    }

    private const string CheckGaveUp = "this check cannot run over content it has not been given";

    private static void ThrowingCheck(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults) =>
        throw new InvalidOperationException(CheckGaveUp);

    private static string Because(ReloadAttempt attempt) => string.Join("; ", attempt.Errors);

    /// <summary>
    /// The base pack as an archive, which is the pack form a whole file can be held open: a folder pack's
    /// files are read one at a time and a refused file is already a fault of the content (ContentPack.Read).
    /// </summary>
    private static string ArchiveOfTheBasePack(WatchFolder folder)
    {
        var archive = folder.PathOf("base.zip");
        ZipFile.CreateFromDirectory(BasePack.Folder, archive);
        return archive;
    }

    private static ReloadPreparation PreparationOver(
        string source,
        HeldBackground background,
        (DefDatabase Defs, CompiledRules Rules) inUse,
        params ContentCheck[] alsoChecking)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        return ReloadPreparation.Of(
            [source],
            [],
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            inUse.Defs,
            inUse.Rules,
            background.Hold,
            [WorldSettingsDef.Check, .. alsoChecking]);
    }
}
