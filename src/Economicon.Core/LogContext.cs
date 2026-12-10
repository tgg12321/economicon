// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The tick and system a logger's lines carry, and for the log's own context the entity (<see cref="JsonLinesLog.CreateLogger(string, LogContext)"/>).
/// A job that logs from its chunks owns one and hands its logger to them: the thread that makes the parallel
/// call sets the tick before the call, and whichever thread runs a chunk writes it into the line. It is the
/// job's and travels with the job, never held by a thread.
/// </summary>
/// <remarks>Set between parallel calls, not while one is running.</remarks>
public sealed class LogContext
{
    public long Tick { get; set; }

    public string System { get; set; } = "";

    // The log's own context alone carries an entity (JsonLinesLog.Entity): a job's is shared by its chunks
    // on several threads, so an entity one chunk set would land on another's lines.
    internal EntityId Entity { get; set; }
}
