// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// One mod whose code a run is running, as a crash report needs it: which pack it came from, which of that
/// pack's modules this is, a type of its own assembly, and the lines it would add to a report of its own.
/// </summary>
/// <remarks>
/// A run hands these to <see cref="CrashGuard.ModsInTheRun"/> when it has made its modules. The report finds
/// the mod an error came from by walking the error's stack to the assembly each frame was built from: a
/// frame of the assembly a mod's own code is in belongs to that mod, and a frame of the engine's own
/// assemblies belongs to none.
/// </remarks>
/// <param name="Pack">The ID and version of the pack the mod's code came in, which the report names.</param>
/// <param name="Module">The ID of the module of that pack this is, <c>pack:name</c>.</param>
/// <param name="Code">
/// A type the mod's own assembly declares, usually the module's own: the report asks it which assembly the
/// mod's code is in, and never calls it.
/// </param>
public sealed record ModInTheRun(VersionedId Pack, string Module, Type Code)
{
    /// <summary>
    /// The lines this mod adds to a crash report, or none where it adds none. A module declares them by
    /// overriding the module API's own method for it, and the run hands that method over here. They are
    /// written in a process that is already failing, so what they come to is bounded in size and in time and
    /// what goes past either bound is cut; a throw from them is recorded against this mod and costs nothing
    /// else in the report.
    /// </summary>
    public Action<TextWriter>? ReportLines { get; init; }
}
