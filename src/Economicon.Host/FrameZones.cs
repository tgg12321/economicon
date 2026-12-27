// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

#if ECONOMICON_ZONES
/// <summary>
/// The names the host opens its profiler zones under, one for each stage of <see cref="GameHost.NextFrame"/>
/// (design section 9): whoever switches <see cref="GameHost.Profiler"/> on reads back what each stage of a
/// frame cost, under these names, and nothing on the frame path has to be timed by hand. The three together
/// are the host's frame; whatever a measuring pass or a game does around it belongs to a zone of its own,
/// which these then sit inside.
/// </summary>
/// <remarks>
/// The host reads no clock for them: the profiler it is handed holds the time source, and a host whose
/// profiler is not capturing records nothing and costs one check a stage.
/// <para>
/// Compiled out with the zones themselves where <c>EconomiconZones</c> is off (quality/Economicon.props): a
/// shipped game holds none of these names and opens none of these zones, and shows system timing alone.
/// Reports name a zone as the text a record carries, never as one of these constants, so nothing outside
/// this assembly goes with them.
/// </para>
/// </remarks>
internal static class FrameZones
{
    /// <summary>Pumping the platform's events, resolving the bindings and submitting what was pressed.</summary>
    public const string Pump = "frame:pump";

    /// <summary>Pumping the platform's own events into the input this frame reads.</summary>
    public const string Events = "frame:events";

    /// <summary>Telling the window whether text is being typed, which is where its input method is loaded.</summary>
    public const string Text = "frame:text";

    /// <summary>Beginning the picture and drawing every open view into it.</summary>
    public const string Views = "frame:views";

    /// <summary>Ending the frame: handing the commands to the GPU and attributing what it has finished.</summary>
    public const string Submit = "frame:submit";
}
#endif
