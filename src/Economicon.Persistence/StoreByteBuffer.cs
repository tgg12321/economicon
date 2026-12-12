// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;

namespace Economicon.Persistence;

/// <summary>
/// The buffer one store's bytes are copied into at a tick boundary, reused from snapshot to snapshot: it
/// grows to what that store's byte form takes the first time and never again, which is what taking a
/// snapshot without allocating rests on (work/m2-snapshots/progress.md, T1, way 1).
/// </summary>
internal sealed class StoreByteBuffer : IBufferWriter<byte>
{
    // What a buffer that has held nothing grows to first. Small: a store of one row is a few dozen bytes,
    // and a store of millions reaches its own size in one doubling from whatever it is asked for.
    private const int FirstBytes = 64;

    private byte[] _bytes = [];
    private int _length;

    /// <summary>The bytes written since the last <see cref="Clear"/>.</summary>
    internal ReadOnlySpan<byte> Written => _bytes.AsSpan(0, _length);

    /// <summary>Takes the buffer back to empty, keeping the memory it grew to.</summary>
    internal void Clear() => _length = 0;

    public void Advance(int count) => _length += count;

    public Memory<byte> GetMemory(int sizeHint = 0) => Grown(sizeHint).AsMemory(_length);

    public Span<byte> GetSpan(int sizeHint = 0) => Grown(sizeHint).AsSpan(_length);

    // Room for at least what was asked for, which is at least one byte: System.Buffers says a writer gives
    // back "a buffer with at least the requested amount of memory"
    // (https://learn.microsoft.com/en-us/dotnet/standard/io/buffers).
    private byte[] Grown(int sizeHint)
    {
        var wanted = int.Max(sizeHint, 1);
        if (_bytes.Length - _length >= wanted)
        {
            return _bytes;
        }

        // Doubling, so a store written in many small pieces grows its buffer a handful of times and not
        // once a piece. What is already written is kept: a store writes its form in several calls.
        Array.Resize(ref _bytes, int.Max(checked(_length + wanted), int.Max(FirstBytes, checked(_bytes.Length * 2))));
        return _bytes;
    }
}
