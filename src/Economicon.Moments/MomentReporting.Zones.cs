// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Moments;

/// <summary>
/// The one place the press path opens a profiler zone, so switching zones off switches off one file's worth
/// of code and takes the names with it (ReportZones.cs, switched by quality/Economicon.props). The zones go
/// into the profiler the host was handed, which is where the stages of its own frame are recorded, so the
/// parts of a press read back inside the frame they were taken in.
/// </summary>
public sealed partial class MomentReporting
{
#if ECONOMICON_ZONES
    private Zone OpenTheBeginZone() => OpenZone(ReportZones.Begin);

    private Zone OpenThePictureZone() => OpenZone(ReportZones.Picture);

    private Zone OpenTheCaptureZone() => OpenZone(ReportZones.Capture);

    private Zone OpenTheBoxZone() => OpenZone(ReportZones.Box);

    private Zone OpenTheLayoutZone() => OpenZone(ReportZones.Layout);

    private Zone OpenTheCopyZone() => OpenZone(ReportZones.Copy);

    private Zone OpenTheAskedZone() => OpenZone(ReportZones.Asked);

    // A press in a host that records nothing opens a zone that holds no ring: closing it does nothing and
    // neither opening nor closing it reads the clock (Economicon.Core.Zone).
    private Zone OpenZone(string name) => _host.Profiler is { } zones ? zones.OpenZone(name) : default;
#else
    private static Zone OpenTheBeginZone() => default;

    private static Zone OpenThePictureZone() => default;

    private static Zone OpenTheCaptureZone() => default;

    private static Zone OpenTheBoxZone() => default;

    private static Zone OpenTheLayoutZone() => default;

    private static Zone OpenTheCopyZone() => default;

    private static Zone OpenTheAskedZone() => default;
#endif
}
