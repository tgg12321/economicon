// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>The single reader side of a publication. Borrowed spans expire on release.</summary>
public interface IViewBuffer<T>
    where T : struct
{
    /// <summary>Maximum number of rows per tick.</summary>
    public int RowCapacity { get; }

    /// <summary>Reserve for one host registration. A closed subscription can still have a copy in flight.</summary>
    public void ClaimReader();

    /// <summary>Take the latest complete pair without waiting. A missing previous tick is -1.</summary>
    public bool TryRead(out long tick, out ReadOnlySpan<T> rows, out long previousTick, out ReadOnlySpan<T> previous);

    /// <summary>Return the borrowed buffer after a successful read.</summary>
    public void Release();
}
