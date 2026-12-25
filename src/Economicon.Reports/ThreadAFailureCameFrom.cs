// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// The engine thread a failure came from, where that is not the thread reporting it. A thread that catches
/// its own failure and hands it to another marks it here, and the report names the thread marked rather than
/// the one it was caught on: the host's simulation thread keeps its fault for the frame to find, and a report
/// made on the frame would otherwise say the simulation was well.
/// </summary>
/// <remarks>
/// The mark rides on the exception, as the job scheduler's mark of a failing chunk's thread does: a failure
/// travels between threads on its own, and nothing else about it is shared.
/// </remarks>
public static class ThreadAFailureCameFrom
{
    // Named for this assembly, so that nothing else putting things on an exception can be read as this.
    private const string Key = "Economicon.Reports.ThreadAFailureCameFrom";

    /// <summary>
    /// Marks <paramref name="failure"/> as having come from a thread of <paramref name="kind"/>. A failure
    /// already marked takes the new mark: whatever hands it on last is nearest the thread reporting it.
    /// </summary>
    public static void Was(Exception failure, EngineThread kind)
    {
        ArgumentNullException.ThrowIfNull(failure);
        failure.Data[Key] = kind;
    }

    /// <summary>
    /// The thread <paramref name="failure"/> was marked as having come from, or none where it came from
    /// whichever thread is holding it now.
    /// </summary>
    public static EngineThread? Of(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return failure.Data[Key] as EngineThread?;
    }
}
