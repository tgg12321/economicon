// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Host;

/// <summary>Rows valid only during this draw. Before the first publication both ticks are -1 and rows are empty.</summary>
public readonly struct ViewLease<T>
    where T : struct
{
    private readonly ViewReader<T>? _reader;
    private readonly long _generation;

    internal ViewLease(ViewReader<T> reader, long generation)
    {
        _reader = reader;
        _generation = generation;
    }

    private ViewReader<T> Reader => _reader is not null && _reader.Active == _generation &&
        _reader.Owner == Environment.CurrentManagedThreadId
        ? _reader
        : throw new InvalidOperationException("Publication rows are only available during their draw.");

    /// <summary>Current publication tick.</summary>
    public long Tick => Reader.Tick;

    /// <summary>Rows of the current publication.</summary>
    public ReadOnlySpan<T> Rows => Reader.Rows.AsSpan(0, Reader.Count);

    /// <summary>Previous published tick when requested, otherwise -1.</summary>
    public long PreviousTick => Reader.PreviousTick;

    /// <summary>Matching rows for interpolation.</summary>
    public ReadOnlySpan<T> Previous => Reader.Previous.AsSpan(0, Reader.PreviousCount);

    /// <summary>True for consecutive, aligned samples only.</summary>
    public bool CanInterpolate => PreviousTick >= 0 && Tick - PreviousTick == 1 && Previous.Length == Rows.Length;
}
