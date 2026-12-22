// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Host;

internal sealed class ViewReader<T>(
    IViewBuffer<T> buffer, bool interpolate, Action<ViewFrame, ViewLease<T>> draw,
    HostFrameReport report, NamespacedId id)
    where T : struct
{
    internal readonly int Owner = Environment.CurrentManagedThreadId;
    internal readonly T[] Rows = new T[buffer.RowCapacity];
    internal readonly T[] Previous = interpolate ? new T[buffer.RowCapacity] : [];
    internal int Count;
    internal int PreviousCount;
    internal long Tick = -1;
    internal long PreviousTick = -1;
    internal long Active;

    internal void Draw(ViewFrame frame)
    {
        if (buffer.TryRead(out var tick, out var rows, out var previousTick, out var previous))
        {
            try
            {
                rows.CopyTo(Rows);
                Count = rows.Length;
                Tick = tick;
                if (interpolate)
                {
                    previous.CopyTo(Previous);
                    PreviousCount = previous.Length;
                    PreviousTick = previousTick;
                }
            }
            finally
            {
                buffer.Release();
            }
        }

        report.Shown.Add((id, Tick < 0 ? null : Tick));
        Active = report.HostFrame;
        try
        {
            draw(frame, new ViewLease<T>(this, Active));
        }
        finally
        {
            Active = 0;
        }
    }
}
