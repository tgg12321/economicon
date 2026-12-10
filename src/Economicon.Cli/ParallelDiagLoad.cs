// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Cli;

/// <summary>
/// The parallel part of a run of <c>econ diag</c>, beside the built-in load: a loop of 64 chunks a tick on
/// the run's job scheduler, each chunk one zone on whichever thread runs it, so the run's trace shows what
/// the scheduler's threads did, each on a track of its own. It writes no metric and no log line: the order
/// lines from several threads reach a log in differs from run to run, and a run's log is the same bytes
/// every time.
/// </summary>
internal sealed class ParallelDiagLoad
{
    /// <summary>The zones one tick opens: one for each chunk.</summary>
    public const int ZonesPerTick = 64;

    private const string ZoneName = "diag.parallel";

    private readonly JobScheduler _scheduler;
    private readonly ChunkZones _job;

    /// <summary>
    /// A load whose chunks run on <paramref name="scheduler"/> and record their zones with
    /// <paramref name="profiler"/>, which is made for the scheduler's <paramref name="threadCount"/> threads.
    /// </summary>
    public ParallelDiagLoad(Profiler profiler, JobScheduler scheduler, int threadCount)
    {
        _scheduler = scheduler;
        _job = new ChunkZones(profiler, threadCount);
    }

    public void RunTick() => _scheduler.Run(_job, ZonesPerTick, chunkSize: 1);

    private sealed class ChunkZones(Profiler profiler, int threadCount) : ChunkJob
    {
        // Which thread runs which chunk is left to chance, and on a busy machine the calling thread can run
        // a whole tick's chunks before a worker wakes. A trace is for seeing every thread, so the first
        // chunk a thread runs waits here until every thread has one: as many threads as a tick has chunks
        // at most, since a thread waiting here keeps its chunk.
        private readonly object _meeting = new();
        private readonly bool[] _arrived = new bool[threadCount];
        private readonly int _threadsToMeet = int.Min(threadCount, ZonesPerTick);
        private int _arrivals;
        private volatile bool _allHaveMet;

        public override void RunChunk(in Chunk chunk)
        {
            using (profiler.OpenZone(ZoneName, chunk))
            {
                if (!_allHaveMet)
                {
                    MeetTheOtherThreads(chunk.ThreadNumber);
                }
            }
        }

        private void MeetTheOtherThreads(int threadNumber)
        {
            lock (_meeting)
            {
                if (!_arrived[threadNumber])
                {
                    _arrived[threadNumber] = true;
                    _arrivals++;
                }

                if (_arrivals >= _threadsToMeet)
                {
                    _allHaveMet = true;
                    Monitor.PulseAll(_meeting);
                }

                while (!_allHaveMet)
                {
                    Monitor.Wait(_meeting);
                }
            }
        }
    }
}
