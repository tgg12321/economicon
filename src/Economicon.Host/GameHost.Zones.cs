// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Host;

/// <summary>
/// The one place the frame path opens a profiler zone, so switching zones off switches off one file's worth
/// of code and takes the names with it (FrameZones.cs, switched by quality/Economicon.props). A build with
/// <c>EconomiconZones</c> off opens nothing: a frame of a shipped game records no zone however its profiler
/// is set, and shows system timing alone (design section 9).
/// </summary>
public sealed partial class GameHost
{
#if ECONOMICON_ZONES
    private Zone OpenThePumpZone() => OpenZone(FrameZones.Pump);

    private Zone OpenTheViewsZone() => OpenZone(FrameZones.Views);

    private Zone OpenTheSubmitZone() => OpenZone(FrameZones.Submit);

    private Zone OpenTheEventsZone() => OpenZone(FrameZones.Events);

    private Zone OpenTheTextZone() => OpenZone(FrameZones.Text);

    // A view's zone carries the view's own pack:name ID, which is the name a module's system is already
    // recorded under (Economicon.Sim.Schedule.Of), so the zones of a hitch name a view the way they name a
    // system. NamespacedId.ToString hands back the text the ID itself holds, so there is no name for this
    // assembly to carry and none for a frame to build.
    private Zone OpenTheZoneOf(NamespacedId view) => OpenZone(view.ToString());

    // A frame of a host that records nothing opens a zone that holds no ring: closing it does nothing and
    // neither opening nor closing it reads the clock (Economicon.Core.Zone).
    private Zone OpenZone(string name) => Profiler is null ? default : Profiler.OpenZone(name);
#else
    private static Zone OpenThePumpZone() => default;

    private static Zone OpenTheViewsZone() => default;

    private static Zone OpenTheSubmitZone() => default;

    private static Zone OpenTheEventsZone() => default;

    private static Zone OpenTheTextZone() => default;

    private static Zone OpenTheZoneOf(NamespacedId view)
    {
        _ = view;
        return default;
    }
#endif
}
