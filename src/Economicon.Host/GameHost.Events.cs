// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Host;

/// <summary>The outbound events the frame reads: one buffer per event type, and the drops they report.</summary>
public sealed partial class GameHost
{
    /// <summary>
    /// Outbound events of one type a frame may fall behind by before the simulation drops the newest: about
    /// 25 seconds of a world publishing one event a tick at the fastest speed the engine ticks at. Taken once
    /// when the buffer opens, so it costs the tick number and the payload per entry and nothing per tick.
    /// </summary>
    public const int DefaultEventCapacity = 1024;

    private readonly List<(NamespacedId Id, int Capacity, Func<int> Dropped)> _outbound = [];
    private bool _reportedDrops;

    /// <summary>
    /// Open a buffer that carries one outbound event type to the frame, before starting the simulation: the
    /// tick callback given to <see cref="SessionPort"/> copies each tick's events into it and the frame reads
    /// them back. Capacity is how many events of this type the frame may fall behind by before the simulation
    /// drops the newest and counts them in <see cref="HostFrameReport.DroppedEvents"/>.
    /// </summary>
    public OutboundEvents<T> OpenEvents<T>(NamespacedId id, int capacity = DefaultEventCapacity)
        where T : unmanaged
    {
        RequireOwner();
        if (id == default)
        {
            throw new ArgumentException("An outbound event type needs an ID.", nameof(id));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        foreach (var open in _outbound)
        {
            if (open.Id == id)
            {
                throw new ArgumentException($"Outbound events {id} are already open.", nameof(id));
            }
        }

        var events = new OutboundEvents<T>(id, capacity);
        _outbound.Add((id, capacity, events.TakeDrops));
        _logger.Write(
            LogLevel.Information, "Opened outbound events {Type} with capacity {Capacity}", id.ToString(), capacity);
        return events;
    }

    private void CountDroppedEvents()
    {
        foreach (var open in _outbound)
        {
            var dropped = open.Dropped();
            if (dropped == 0)
            {
                continue;
            }

            Report.DroppedEvents += dropped;
            if (_reportedDrops)
            {
                continue;
            }

            // Once per episode: a frame that stopped long enough to fill a buffer fills it again every frame
            // after, and the report's running count is what says how much was lost.
            _reportedDrops = true;
            _logger.Write(
                LogLevel.Warning,
                "Dropped {Count} outbound events of {Type} with capacity {Capacity}. Later drops are counted, not logged",
                dropped,
                open.Id.ToString(),
                open.Capacity);
        }
    }
}
