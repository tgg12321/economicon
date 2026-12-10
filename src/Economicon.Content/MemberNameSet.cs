// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// The names an object has already used, one set per nesting level, so a repeated key is caught without a
/// string per member name: a name is a slice of the file's bytes, compared byte for byte. The sets are
/// reused down the nesting, so a file of 20,000 objects allocates as many dictionaries as it is deep.
/// </summary>
internal sealed class MemberNameSet
{
    private readonly SliceComparer _comparer;
    private readonly List<Dictionary<NameSlice, ContentLocation>> _byDepth = [];

    internal MemberNameSet(ReadOnlyMemory<byte> source) => _comparer = new SliceComparer(source);

    /// <summary>The empty set of names for an object at this depth.</summary>
    internal Dictionary<NameSlice, ContentLocation> Enter(int depth)
    {
        while (_byDepth.Count <= depth)
        {
            _byDepth.Add(new Dictionary<NameSlice, ContentLocation>(_comparer));
        }

        var names = _byDepth[depth];
        names.Clear();
        return names;
    }

    /// <summary>A member name as a slice of the file's bytes.</summary>
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct NameSlice(int Start, int Length);

    // Ordinal by construction: two names are the same name exactly when they are the same bytes. The hash is
    // FNV-1a over those bytes, so it does not depend on the runtime's per-process string hash seed.
    private sealed class SliceComparer(ReadOnlyMemory<byte> source) : IEqualityComparer<NameSlice>
    {
        private const ulong FnvOffsetBasis = 0xCBF2_9CE4_8422_2325;
        private const ulong FnvPrime = 0x0000_0100_0000_01B3;

        public bool Equals(NameSlice a, NameSlice b) =>
            source.Span.Slice(a.Start, a.Length).SequenceEqual(source.Span.Slice(b.Start, b.Length));

        public int GetHashCode(NameSlice name)
        {
            var bytes = source.Span.Slice(name.Start, name.Length);
            var hash = FnvOffsetBasis;
            foreach (var b in bytes)
            {
                hash = (hash ^ b) * FnvPrime;
            }

            return unchecked((int)(hash ^ (hash >> 32)));
        }
    }
}
