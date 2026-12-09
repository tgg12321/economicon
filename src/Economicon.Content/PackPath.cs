// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The one rule for a path inside a pack: relative to the pack root, forward slashes, no way out of the pack
/// and nothing only one operating system could hold. Applied both to a path a caller asks for and to every
/// name found in a pack, so a pack that reads on one machine reads the same on the others.
/// </summary>
internal static class PackPath
{
    /// <summary>
    /// Why <paramref name="path"/> is not a path inside a pack, or <see langword="null"/> when it is one.
    /// </summary>
    internal static string? Fault(string path)
    {
        if (path.Length == 0)
        {
            return "a path inside a pack cannot be empty";
        }

        if (path.Length > ContentLimits.MaxPathLength)
        {
            return FormattableString.Invariant(
                $"a path inside a pack cannot be longer than {ContentLimits.MaxPathLength} characters");
        }

        if (path[0] == '/')
        {
            return "a path inside a pack is relative to the pack, so it cannot start with '/'";
        }

        if (path[^1] == '/')
        {
            return "a path inside a pack names a file, so it cannot end with '/'";
        }

        return FaultInCharacters(path) ?? FaultInSegments(path);
    }

    private static string? FaultInCharacters(string path)
    {
        foreach (var character in path)
        {
            if (character == '\\')
            {
                return "a path inside a pack separates folders with '/', never '\\'";
            }

            if (character == ':')
            {
                return "a path inside a pack cannot name a drive or a stream, so it cannot hold ':'";
            }

            if (character < ' ')
            {
                return "a path inside a pack cannot hold a control character";
            }
        }

        return null;
    }

    private static string? FaultInSegments(string path)
    {
        var start = 0;
        while (start <= path.Length)
        {
            var end = path.IndexOf('/', start);
            var segment = path.AsSpan(start, (end < 0 ? path.Length : end) - start);
            if (segment.Length == 0)
            {
                return "a path inside a pack cannot hold an empty folder name";
            }

            if (segment is "." or "..")
            {
                return "a path inside a pack cannot hold '.' or '..'";
            }

            if (end < 0)
            {
                return null;
            }

            start = end + 1;
        }

        return null;
    }
}
