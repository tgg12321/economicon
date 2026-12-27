// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Moments;

#if ECONOMICON_ZONES
/// <summary>
/// The names the press path opens its profiler zones under, one for each part of the work one press does
/// (design section 9): the press is the only frame of a report that does any work at all, and these say
/// which part of it a frame spent its time on. They are opened inside the host's own frame zone
/// (<c>Economicon.Host.FrameZones</c>), so a captured hitch of a press frame names the part that was slow.
/// </summary>
/// <remarks>
/// Nothing here reads a clock: the zones are opened in the profiler the host was handed, and a press in a
/// host whose profiler is not capturing records nothing and costs one check a part.
/// <para>
/// Compiled out with the host's own zones where <c>EconomiconZones</c> is off (quality/Economicon.props): a
/// shipped game holds none of these names and opens none of these zones. Whatever reports a part names it as
/// the text a record carries, never as one of these constants, so nothing outside this assembly goes with
/// them (ZonesCompiledOutTests).
/// </para>
/// </remarks>
internal static class ReportZones
{
    /// <summary>Beginning the request: the report's folder made on disk and the run's private text read.</summary>
    public const string Begin = "report:begin";

    /// <summary>Reading the views the frame drew and selecting the picture of what the window last showed.</summary>
    public const string Picture = "report:picture";

    /// <summary>Beginning that picture's capture: the slot it is downloaded into and the copy pass.</summary>
    public const string Capture = "report:capture";

    /// <summary>Building the box's screen out of the pack's defs and styling it.</summary>
    public const string Box = "report:box";

    /// <summary>Laying the box out over the window it stands in.</summary>
    public const string Layout = "report:layout";

    /// <summary>Queueing the copy of the world the simulation takes at a boundary of its own.</summary>
    public const string Copy = "report:copy";

    /// <summary>
    /// The pointer reported over the box and what it asked for, which is where the box's own pointer path is
    /// walked for the first time (<c>MomentReporting.WhatTheReportTook</c>).
    /// </summary>
    public const string Asked = "report:asked";
}
#endif
