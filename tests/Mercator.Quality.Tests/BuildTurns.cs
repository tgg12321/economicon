// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Quality.Tests;

/// <summary>
/// Lets a few of the builds these tests start run at once and has the rest wait for a turn. A build is stopped at
/// a time limit sized for one that has the processors largely to itself, and thirteen side by side took each
/// other past it. The limit starts once the turn has come, so waiting for one costs a build none of its time.
/// </summary>
/// <remarks>
/// A turn is a file held open so that nobody else can open it. The operating system closes it when the process
/// holding it ends, however it ends, so a killed test program gives its turns back; a named semaphore would keep
/// them. The files are in the temp folder, so every test program on the machine shares them, those checking
/// another checkout included.
/// </remarks>
internal sealed class BuildTurns(string folder, int atOnce)
{
    /// <summary>
    /// Names the folder the turns are kept in, for a check that is itself run inside a turn: its builds would
    /// otherwise wait, on that check's own time, for turns that checks like it are holding.
    /// </summary>
    public const string FolderVariable = "MERCATOR_BUILD_TURNS";

    /// <summary>Nothing tells a process that another has let go of a file, so a waiting one looks this often.</summary>
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(100);

    private static readonly string Shared =
        Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } named
            ? named
            : Path.Combine(TempFolder.Path, "mercator-build-turns");

    // One build of this process looks at a time and the rest wait behind it in order. With all of them looking,
    // whose turn it is would be chance, and the one build of a small check could lose to a large one for minutes.
    private readonly Lock _line = new();
    private Task _lastInLine = Task.CompletedTask;

    /// <summary>
    /// The turns of single builds: three at once on a PC of 32 processors, whose agents have half. With two of
    /// <see cref="ForALongRun"/> beside them, five was the most seen running, where there had been thirteen.
    /// </summary>
    public static BuildTurns ForABuild { get; } =
        new(Path.Combine(Shared, "build"), Math.Max(2, Environment.ProcessorCount / 5));

    /// <summary>
    /// The turns of what builds the whole repository or runs a check of its own, and so keeps its turn for
    /// minutes. Apart from the others, so that a single build never waits for one of these to finish.
    /// </summary>
    public static BuildTurns ForALongRun { get; } =
        new(Path.Combine(Shared, "long-run"), Math.Max(1, Environment.ProcessorCount / 8));

    /// <summary>Waits for a turn and takes it. Disposing what comes back gives it to the next in line.</summary>
    public Task<IDisposable> TakeAsync()
    {
        lock (_line)
        {
            var taking = TakeAfterAsync(_lastInLine);
            _lastInLine = taking;
            return taking;
        }
    }

    private async Task<IDisposable> TakeAfterAsync(Task theOneBefore)
    {
        // Waited for however it ended: a build that could not look at the turns is that build's failure alone.
        await Task.WhenAny(theOneBefore);
        Directory.CreateDirectory(folder);
        while (true)
        {
            for (var turn = 0; turn < atOnce; turn++)
            {
                if (TakenUnlessHeld(Path.Combine(folder, FormattableString.Invariant($"{turn}.turn"))) is { } taken)
                {
                    return taken;
                }
            }

            await Task.Delay(BetweenLooks);
        }
    }

    private static FileStream? TakenUnlessHeld(string turn)
    {
        try
        {
            return new FileStream(turn, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        // Not a missing folder, which is an IOException too: that turn would never come.
        catch (IOException held) when (held is not DirectoryNotFoundException)
        {
            return null;
        }
    }
}
