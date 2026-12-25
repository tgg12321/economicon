// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core.Jobs;
using Economicon.Reports;

namespace SampleScene.Run;

/// <summary>
/// The sample's switch for failing on purpose on one named kind of thread, so that the owner - and a test -
/// can see what a real hosted game leaves behind when it crashes. A run that was not asked to crash makes
/// none of this: the frame draws its views and the simulation advances its session exactly as they do
/// without the switch.
/// </summary>
/// <param name="where">Which kind of thread this run fails on, one of <see cref="TheKinds"/>.</param>
internal sealed class CrashOnPurpose(string where)
{
    /// <summary>The frame thread, which in a game is the program's own.</summary>
    public const string OnTheFrame = "frame";

    /// <summary>The thread the simulation advances on.</summary>
    public const string InTheSimulation = "simulation";

    /// <summary>A worker of the job scheduler, running one chunk of a parallel call the simulation made.</summary>
    public const string OnAJobWorker = "job-worker";

    /// <summary>
    /// The tick the run fails on, so that its report names a tick it really reached rather than the zero it
    /// started at. The tick before it is where the run saves the way back, so a crash has one to offer.
    /// </summary>
    public const long TickItFailsOn = 2;

    private int _saved;

    /// <summary>The kinds of thread a run can be asked to fail on.</summary>
    public static ImmutableArray<string> TheKinds => [OnTheFrame, InTheSimulation, OnAJobWorker];

    /// <summary>
    /// Whether this run fails in a chunk of a parallel call, which only a worker can take: the simulation
    /// such a run advances needs a thread more than its own work does.
    /// </summary>
    public bool NeedsAWorker => string.Equals(where, OnAJobWorker, StringComparison.Ordinal);

    /// <summary>The same kinds as one line, for the refusal a word that is none of them gets.</summary>
    public static string TheKindsInWords => string.Join(", ", TheKinds.Select(kind => $"'{kind}'"));

    /// <summary>What a run raises, naming the thread, so that a report reads without the sample beside it.</summary>
    public static string TheErrorOn(string thread) => $"The sample was asked to fail on the {thread}.";

    /// <summary>
    /// The failure itself, marked with the engine thread it came from. The mark is what tells the program's
    /// own catches that this is no refusal of theirs to turn into a message and a code, but a crash
    /// (<see cref="Program"/>).
    /// </summary>
    public static InvalidOperationException TheFailureOn(string thread, EngineThread kind)
    {
        var failure = new InvalidOperationException(TheErrorOn(thread));
        ThreadAFailureCameFrom.Was(failure, kind);
        return failure;
    }

    /// <summary>
    /// Fails where this run was asked to fail on the frame thread and has reached the tick it fails on. It is
    /// called from a view, which is the frame path itself, so the failure reaches the top of the frame thread
    /// exactly as a fault in a game's own drawing would.
    /// </summary>
    public void IfTheFrameWasAskedTo(long tick)
    {
        if (string.Equals(where, OnTheFrame, StringComparison.Ordinal) && tick >= TickItFailsOn)
        {
            throw TheFailureOn("frame thread", EngineThread.Frame);
        }
    }

    /// <summary>
    /// The advance the simulation thread runs in place of the session's own: it saves the way back once, the
    /// tick before the failing one, and then fails as the run was asked to - in the simulation itself, or in
    /// a chunk of a parallel call, which the scheduler runs on a worker and throws again on this thread.
    /// A run asked to fail on the frame thread still saves here, since that is where a game saves from.
    /// </summary>
    public Func<bool> Instead(Func<long> tick, Func<bool> advance, JobScheduler jobs, Action saveTheWayBack) =>
        () =>
        {
            var reached = tick();
            if (reached >= TickItFailsOn - 1 && Interlocked.Exchange(ref _saved, 1) == 0)
            {
                // Before the failing tick is published: a run failing on the frame thread watches for that
                // tick, so the way back has to be written and told of before the frame can see it.
                saveTheWayBack();
            }

            if (reached < TickItFailsOn)
            {
                return advance();
            }

            if (string.Equals(where, InTheSimulation, StringComparison.Ordinal))
            {
                throw TheFailureOn("simulation thread", EngineThread.Simulation);
            }

            if (string.Equals(where, OnAJobWorker, StringComparison.Ordinal))
            {
                jobs.Run(new ChunksThatFailOnAWorker(), ChunksThatFailOnAWorker.Chunks, chunkSize: 1);
            }

            return advance();
        };

    /// <summary>
    /// A parallel call whose failing chunk is always one a worker ran. Which thread takes which chunk is not
    /// fixed, so the chunk the calling thread takes waits instead of throwing: the lowest-numbered chunk that
    /// threw - the one the caller is given - is then a worker's every time. The engine's own crash smoke
    /// program has the same trick for the same reason.
    /// </summary>
    private sealed class ChunksThatFailOnAWorker : ChunkJob
    {
        /// <summary>Chunks enough that a worker takes one, with none to spare for a thread doing nothing.</summary>
        public const int Chunks = 2;

        // Only bounds a run whose workers never start: a working scheduler wakes one before the caller's
        // first chunk, so the wait is over in microseconds. A number of milliseconds rather than a span,
        // because a presentation assembly holds no static field of its own.
        private const int WaitForAWorkerMilliseconds = 5000;

        private int _aWorkerThrew;

        public override void RunChunk(in Chunk chunk)
        {
            if (chunk.ThreadNumber == 0)
            {
                SpinWait.SpinUntil(() => Volatile.Read(ref _aWorkerThrew) != 0, WaitForAWorkerMilliseconds);
                return;
            }

            Volatile.Write(ref _aWorkerThrew, 1);
            throw TheFailureOn("job worker", EngineThread.JobWorker);
        }
    }
}
