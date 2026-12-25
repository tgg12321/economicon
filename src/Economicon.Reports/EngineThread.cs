// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>The kinds of thread the engine starts work on, which a crash report names.</summary>
public enum EngineThread
{
    /// <summary>The thread the frame loop runs on, which is the program's own.</summary>
    Frame,

    /// <summary>The thread the simulation advances on.</summary>
    Simulation,

    /// <summary>A worker of the job scheduler, running one chunk of a parallel call.</summary>
    JobWorker,

    /// <summary>Work the engine put on a task, off the frame and simulation threads.</summary>
    Background,
}
