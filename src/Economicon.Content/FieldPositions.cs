// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// Consecutive defs often write the same paths in the same order. Share those names and store
/// coordinates relative to the def's own file. Merges can cross files, and neither line nor
/// column has a 16-bit limit, so retain the original fields whenever offsets cannot represent them.
/// </summary>
internal sealed class FieldPositions
{
    private readonly string[] _paths;
    private readonly Offset[] _offsets;
    private ImmutableArray<BoundField> _fields;

    public FieldPositions(ContentLocation origin, List<BoundField> fields, ref string[] paths)
    {
        var same = paths.Length == fields.Count;
        for (var i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var where = field.Where;
            if (!string.Equals(where.Pack, origin.Pack, StringComparison.Ordinal) ||
                !string.Equals(where.Path, origin.Path, StringComparison.Ordinal) ||
                where.Line - origin.Line is < 0 or > ushort.MaxValue ||
                where.Column is < 0 or > ushort.MaxValue)
            {
                _paths = [];
                _offsets = [];
                _fields = [.. fields];
                return;
            }

            same = same && ReferenceEquals(paths[i], field.Path);
        }

        if (!same)
        {
            paths = new string[fields.Count];
            for (var i = 0; i < fields.Count; i++)
            {
                paths[i] = fields[i].Path;
            }
        }

        _paths = paths;
        _offsets = new Offset[fields.Count];
        for (var i = 0; i < fields.Count; i++)
        {
            var where = fields[i].Where;
            _offsets[i] = new Offset((ushort)(where.Line - origin.Line), (ushort)where.Column);
        }
    }

    // Preserve array identity across calls, even if two readers first inspect the same def together.
    public ImmutableArray<BoundField> All(ContentLocation origin)
    {
        if (_fields.IsDefault)
        {
            var fields = ImmutableArray.CreateBuilder<BoundField>(_paths.Length);
            for (var i = 0; i < _paths.Length; i++)
            {
                fields.Add(new BoundField(_paths[i], At(origin, i)));
            }

            ImmutableInterlocked.InterlockedInitialize(ref _fields, fields.MoveToImmutable());
        }

        return _fields;
    }

    public ContentLocation? WhereOf(ContentLocation origin, string path)
    {
        if (_offsets.Length == 0)
        {
            foreach (var field in All(origin))
            {
                if (string.Equals(field.Path, path, StringComparison.Ordinal))
                {
                    return field.Where;
                }
            }

            return null;
        }

        var index = Array.IndexOf(_paths, path);
        return index < 0 ? null : At(origin, index);
    }

    private ContentLocation At(ContentLocation origin, int index)
    {
        var offset = _offsets[index];
        return origin with { Line = origin.Line + offset.Lines, Column = offset.Column };
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Offset(ushort Lines, ushort Column);
}
