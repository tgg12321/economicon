// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Builds a file's table of values. A container's children are gathered on a stack while it is open and
/// copied into one contiguous run when it closes, so walking a container's children touches one stretch of
/// memory. The arrays are trimmed when the file is finished, so what a read file keeps is what it holds and
/// not the capacity it grew through.
/// </summary>
internal sealed class ValueTable
{
    // A content file runs about one value per 12 bytes of source (T1, measured on the 6.9 MB file at
    // content-read size), so starting there costs no doubling on a typical file and little on any file.
    private const int SourceBytesPerValue = 12;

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

    internal ContentFile Finish(string pack, string path, ReadOnlyMemory<byte> source)
    {
        Array.Resize(ref _nodes, _nodeCount);
        Array.Resize(ref _children, _childCount);
        return new ContentFile(pack, path, source, _nodes, _children);
    }
}
