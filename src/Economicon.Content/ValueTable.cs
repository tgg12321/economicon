// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Builds a file's table of values. A container's children are gathered on a stack while it is open and
/// copied into one contiguous run when it closes, so walking a container's children touches one stretch of
/// memory. The arrays are handed to the finished file as they are, with the count of what is in them: a copy
/// to trim them costs as much as building them, and a tree is read, bound and dropped one file at a time, so
/// the slack of the one file being read is never memory a load keeps
/// (work/m3-defs-binding/progress.md, T10).
/// </summary>
internal sealed class ValueTable
{
    // A content file runs about one value per 10 bytes of source, measured over the def files of the
    // content-read shape (580,001 values in 5,867 kB) and of the sample base pack. Sized a little under
    // that, so the arrays are allocated once for a file of ordinary defs rather than doubling their way up
    // from a low estimate: a read of the content-read shape allocated 3.9 times the table it kept while the
    // estimate was 12 bytes a value and the arrays were trimmed on the way out (T10).
    private const int SourceBytesPerValue = 8;

    private ContentNode[] _nodes;
    private int[] _children;
    private int[] _open = new int[16];
    private int _nodeCount;
    private int _childCount;
    private int _openCount;

    internal ValueTable(int sourceLength)
    {
        var expected = int.Max(16, sourceLength / SourceBytesPerValue);
        _nodes = new ContentNode[expected];
        _children = new int[expected];
    }

    /// <summary>Adds a value and gives back its index.</summary>
    internal int Add(ContentValueKind kind, int line, int column, int textStart, int textLength)
    {
        if (_nodeCount == _nodes.Length)
        {
            Array.Resize(ref _nodes, _nodes.Length * 2);
        }

        _nodes[_nodeCount] = new ContentNode
        {
            Kind = kind,
            Line = line,
            Column = column,
            TextStart = textStart,
            TextLength = textLength,
        };
        return _nodeCount++;
    }

    /// <summary>Remembers a value as a child of whichever container is open.</summary>
    internal void HoldAsChild(int index)
    {
        if (_openCount == _open.Length)
        {
            Array.Resize(ref _open, _open.Length * 2);
        }

        _open[_openCount++] = index;
    }

    /// <summary>Where the children of a container about to be read begin on the stack.</summary>
    internal int Mark() => _openCount;

    /// <summary>
    /// Closes a container: the children held since <paramref name="mark"/> become one run. The container
    /// itself is held by whoever read it, so a value is pushed exactly once however deep it sits.
    /// </summary>
    internal void Close(int index, int mark)
    {
        var count = _openCount - mark;
        while (_childCount + count > _children.Length)
        {
            Array.Resize(ref _children, _children.Length * 2);
        }

        Array.Copy(_open, mark, _children, _childCount, count);
        _nodes[index].ChildStart = _childCount;
        _nodes[index].ChildCount = count;
        _childCount += count;
        _openCount = mark;
    }

    // Records have no scalar text. Use that length for the extent of the record including both braces.
    internal void CloseRecord(int index, int mark, int end)
    {
        _nodes[index].TextLength = end - _nodes[index].TextStart;
        Close(index, mark);
    }

    internal ContentFile Finish(string pack, string path, ReadOnlyMemory<byte> source) =>
        new(pack, path, source, _nodes, _nodeCount, _children);
}
