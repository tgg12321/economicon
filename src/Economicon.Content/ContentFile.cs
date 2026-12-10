// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One file of a pack, read: the pack and path it came from, and the tree of values it holds. Reach the
/// values through <see cref="Root"/>; each one knows the pack, path, line and column it was written at.
/// </summary>
public sealed class ContentFile
{
    private readonly ContentNode[] _nodes;
    private readonly int[] _children;

    // The table is handed over as it was built, slack and all, rather than copied to fit, so the count of
    // what is in it comes with it (ValueTable).
    internal ContentFile(
        string pack, string path, ReadOnlyMemory<byte> source, ContentNode[] nodes, int values, int[] children)
    {
        Pack = pack;
        Path = path;
        Source = source;
        _nodes = nodes;
        _children = children;
        ValueCount = values;
    }

    /// <summary>The ID of the pack this file came from.</summary>
    public string Pack { get; }

    /// <summary>This file's path inside its pack, separated by forward slashes.</summary>
    public string Path { get; }

    /// <summary>The file's one top-level value.</summary>
    public ContentValue Root => new(this, 0);

    /// <summary>How many values the file holds, containers and members included.</summary>
    public int ValueCount { get; }

    // The file's own bytes, kept so a value's text is a slice of them rather than a string per value.
    internal ReadOnlyMemory<byte> Source { get; }

    internal ref readonly ContentNode NodeAt(int index) => ref _nodes[index];

    internal int ChildAt(int index) => _children[index];
}
