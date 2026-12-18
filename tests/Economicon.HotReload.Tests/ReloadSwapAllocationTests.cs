// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;

using NUnit.Framework;

using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// What a reload costs the tick it lands on, and what it costs off the tick. The swap is the one moment a
/// reload touches a running world, and it happens inside a tick a frame is waiting on: it has to allocate
/// nothing, or the reload the player asked for is itself the hitch. Preparing the candidate allocates
/// freely, which is the reason it runs in the background, and this fixture reports those bytes beside the
/// swap's so the two are never confused.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class ReloadSwapAllocationTests
{
    private const string Pack = "base";

    // Both read once, off the measured path: building the command type's ID per submit allocates, and so
    // does a method group converted to a delegate where it is used (work/m2-commands-events, T10).
    private static readonly NamespacedId ReloadCommand = new(ContentReloads.CommandType);
    private static readonly CommandPayloadWriter<ContentReload> WriteReload = ContentReload.Write;

    [Test]
    public void Advance_ApplyingAReloadCommandAfterWarmUp_AllocatesNothing()
    {
        using var host = new TickingWorld();
        var prepared = DefDatabase.None();
        var fingerprint = ContentFingerprint.OfNoPacks([]);

        var allocated = Allocation.Measure(
            warmUpRuns: 3,
            measuredRuns: 5,
            _ => ReloadAndAdvance(host.World, prepared, fingerprint));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(host.World.Reloads, Is.EqualTo(8), "a run submitted a reload that never applied");
        });
    }

    /// <summary>
    /// The bytes the swap's are read against: the same measurement over the work the swap is the end of,
    /// which opens the packs, reads every def file and builds a database, and therefore allocates megabytes.
    /// It is here so that the zero above is known to be a measurement of real work and not of a path the
    /// fixture never reached.
    /// </summary>
    [Test]
    public void Begin_PreparingACandidateAfterWarmUp_AllocatesTheBytesTheTickIsSpared()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        var background = new HeldBackground();
        var preparation = ReloadPreparationTests.PreparationOver(folder, background);

        var allocated = Allocation.Measure(
            warmUpRuns: 1,
            measuredRuns: 1,
            _ => PrepareOneCandidate(preparation, background));

        TestContext.Out.WriteLine($"preparing one candidate allocated {allocated} bytes");
        Assert.That(allocated, Is.GreaterThan(0), "the load the tick is spared allocated nothing at all");
    }

    private static void ReloadAndAdvance(World world, DefDatabase prepared, ContentFingerprint fingerprint)
    {
        var staged = world.StageReload(prepared, fingerprint);
        world.Submit(ReloadCommand, playerSlot: 0, world.Tick, sequence: 0, staged, WriteReload);
        world.Advance();
    }

    // One whole preparation on the measuring thread: what the host asks for, the load the background seam
    // holds, and the attempt the host takes back.
    private static void PrepareOneCandidate(ReloadPreparation preparation, HeldBackground background)
    {
        preparation.Begin(new PackEdit(Pack, ["defs/things.json"]), peers: 1);
        background.ReleaseOne();
        preparation.TryTakeAttempt(out _);
    }
}
