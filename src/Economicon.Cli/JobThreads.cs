// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The thread count <c>econ</c> hands a job scheduler when nobody says otherwise. The engine reads no core
/// count itself (a result may not depend on one), so the host does, here. Public so the tests can read it,
/// as <see cref="DiagLoad"/> is.
/// </summary>
public static class JobThreads
{
    /// <summary>
    /// The default on this machine, from the logical processors this process may use: the runtime's count
    /// already leaves out the ones an affinity mask or a job keeps the process off.
    /// </summary>
    public static int Default => DefaultFor(Environment.ProcessorCount);

    /// <summary>
    /// The default on a machine of <paramref name="logicalProcessors"/>: one fewer, so a core is left to the
    /// frame and everything else, and at least the one thread that makes the call (design section 4.5). A
    /// scheduler's thread count counts the calling thread (work/m1-jobs/questions.md, A5).
    /// </summary>
    public static int DefaultFor(int logicalProcessors) => int.Max(1, logicalProcessors - 1);
}
