// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Host;

/// <summary>
/// The view that took the longest of one frame's drawing, so a frame the engine's own work made late says
/// which view it drew slowly (work/even-frames/goal.md, <i>A late frame says why</i>). The view is named by
/// its own <c>pack:name</c> ID, which is the name its profiler zone carries too, so a mod's view reads the
/// same wherever a run reports it.
/// </summary>
/// <param name="View">Which view it was.</param>
/// <param name="CpuTime">What that view's own drawing cost the thread that owns the host.</param>
public readonly record struct SlowestView(NamespacedId View, TimeSpan CpuTime)
{
    /// <summary>
    /// Writes <paramref name="slowest"/> onto <paramref name="json"/> under <paramref name="property"/>: the
    /// view's ID and what its drawing cost, or null where no view drew. Serialized outside the frame loop,
    /// as the rest of the frame report is.
    /// </summary>
    internal static void WriteTo(Utf8JsonWriter json, string property, SlowestView? slowest)
    {
        if (slowest is not { } view)
        {
            json.WriteNull(property);
            return;
        }

        json.WriteStartObject(property);
        json.WriteString("view", view.View.ToString());
        json.WriteNumber("cpuTimeMilliseconds", view.CpuTime.TotalMilliseconds);
        json.WriteEndObject();
    }
}
