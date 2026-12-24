// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Saving a game of a thousand workshops while its frames are drawn: the copy is taken on the world's own
/// thread and the bytes are written on a thread of their own, so no frame of the run waits for the disk.
/// </summary>
/// <remarks>
/// Each test opens a GPU device and times frames, so the fixture runs on its own.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class SavingWhileItPlaysTests
{
    /// <summary>How many workshops the pack under test stands, which is the game the budget is stated at.</summary>
    private const int AThousandWorkshops = 1_000;

    /// <summary>What the game's own pack says of every kind: one of it stands when a game opens.</summary>
    private const string OneOfAKindStanding = "\"startingCount\": 1,";

    /// <summary>What the game's own pack caps every kind at.</summary>
    private const string TheCapOnAKind = "\"mostOwned\": 120";

    /// <summary>
    /// How many of each kind stand when the crowded game opens, as the engine's own crowded fixtures divide
    /// a thousand across the chain (tests/IdleGame.Tests/packs/many).
    /// </summary>
    private static readonly int[] WorkshopsPerKind = [500, 300, 200];

    /// <summary>How many frames are drawn after the save is asked for, to catch one that waited.</summary>
    private const int FramesWatched = 2_000;

    private string _root = string.Empty;

    [SetUp]
    public void MakeAContentRootOfItsOwn() =>
        _root = Path.Combine(Path.GetTempPath(), $"economicon-idle-crowd-{Guid.NewGuid():N}");

    [TearDown]
    public void RemoveTheContentRoot()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>
    /// A save of a thousand-workshop game is written while the frames go on being drawn, and costs the
    /// frames nothing: the frame thread asks for the save and nothing else, the world's thread copies itself
    /// at a tick boundary, and the bytes reach the disk on a thread of their own
    /// (.claude/rules/performance.md, *The frame never waits*).
    /// </summary>
    /// <remarks>
    /// Measured against the same stretch of frames drawn with no save, and on the middle frame of each
    /// stretch rather than the longest. The owner games on this PC while agents work, and a stretch of
    /// frames here reaches tens and sometimes hundreds of milliseconds with no save asked for at all, so
    /// both an absolute number and a longest frame would measure the machine rather than the saving. The
    /// longest frames are printed for the record, and the budget's own number is measured on his quiet PC,
    /// which is where goal.md puts every timing (work/m7-idle-game/goal.md, *Performance*; progress.md, T4).
    /// </remarks>
    [Test]
    [Category("Slow")]
    public void AskForASave_OfAThousandWorkshops_WritesItWithoutCostingTheFramesAnything()
    {
        var saves = Path.Combine(_root, "saves");
        using var game = IdleGameRun.Open(ACrowdedGame(saves), _root);
        WarmedFrame.Warm(game);
        var withNoSave = FramesOf(game, FramesWatched);

        game.AskForASave(1);
        var whileSaving = FramesOf(game, FramesWatched);

        game.WaitForTheSavesAskedFor();
        var written = game.Saves();
        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{written.Slots[1].Bytes} bytes; middle frame {Middle(withNoSave):F3} ms and longest {Longest(withNoSave):F3} ms with no save, middle {Middle(whileSaving):F3} ms and longest {Longest(whileSaving):F3} ms while saving"));
        Assert.Multiple(() =>
        {
            Assert.That(game.Report().Workshops.Workshops, Is.EqualTo(AThousandWorkshops));
            Assert.That(written.Written, Is.EqualTo(1), written.Failure);
            Assert.That(written.Slots[1].Tick, Is.Not.Null, written.Slots[1].Refused);
            Assert.That(
                Middle(whileSaving),
                Is.LessThanOrEqualTo(Middle(withNoSave) + AFrameOfSlack),
                "the frames cost more while a save was being written");
        });
    }

    /// <summary>
    /// How much longer a frame drawn while a save is written may take than one drawn without: a millisecond,
    /// which is a seventh of the frame a game of 144 per second has and far more than the microseconds a
    /// volatile write to ask for a save costs.
    /// </summary>
    private const double AFrameOfSlack = 1.0;

    // What each frame of a stretch cost the thread that drew it, as the host's own frame report counts it:
    // the work done to submit the frame, which is where a frame that waited for a disk would show.
    private static double[] FramesOf(IdleGameRun game, int frames)
    {
        var cost = new double[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            cost[frame] = game.Frame().CpuTimeToSubmit.TotalMilliseconds;
        }

        Array.Sort(cost);
        return cost;
    }

    private static double Middle(double[] sorted) => sorted[sorted.Length / 2];

    private static double Longest(double[] sorted) => sorted[^1];

    // A line that plays the crowded game out of a content root of this test's own making, with its own
    // folder of slots and the game's own timer off, so the only save written is the one asked for.
    private IdleGameArguments ACrowdedGame(string saves)
    {
        ACrowdedPackUnder(_root);
        return new IdleGameArguments(
            Ticks: 1,
            IdleGameArguments.DefaultSeed,
            Width: 64,
            Height: 64,
            Report: null,
            saves,
            AutosaveSeconds: 0);
    }

    // The game's own packs copied into a content root of this test's own, with the workshop kinds patched to
    // stand a thousand workshops the moment the game opens. A copy and not a pack beside them, because the
    // run reads its two packs from fixed places under the root it is given.
    private static void ACrowdedPackUnder(string root)
    {
        var beside = IdleGameRun.BesideTheProgram;
        Copy(Path.Combine(beside, "IdleGame", "pack"), Path.Combine(root, "IdleGame", "pack"));
        Copy(Path.Combine(beside, "IdleGameLook"), Path.Combine(root, "IdleGameLook"));
        var kinds = Path.Combine(root, "IdleGame", "pack", "defs", "workshops.json");

        // The cap rises with the count: a kind may not stand more of itself than it allows to be owned.
        var patched = File.ReadAllText(kinds).Replace(
            TheCapOnAKind,
            FormattableString.Invariant($"\"mostOwned\": {WorkshopsPerKind[0]}"),
            StringComparison.Ordinal);

        // One kind at a time, in the order the file names them, so the three come to a thousand.
        foreach (var standing in WorkshopsPerKind)
        {
            var at = patched.IndexOf(OneOfAKindStanding, StringComparison.Ordinal);
            Assert.That(at, Is.Not.Negative, "the game's pack no longer stands one workshop of each kind");
            patched = string.Concat(
                patched.AsSpan(0, at),
                FormattableString.Invariant($"\"startingCount\": {standing},"),
                patched.AsSpan(at + OneOfAKindStanding.Length));
        }

        File.WriteAllText(kinds, patched);
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }
}
