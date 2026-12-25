// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Economicon.Analyzers;

/// <summary>
/// Where in a source file something a generator read was written, as plain values. What a generator's steps
/// carry is compared from one run to the next, so it must not be the compiler's own <see cref="Location"/>:
/// that holds the syntax tree it was read from, which an edit anywhere in the file replaces, so a refusal
/// holding one would be made again after every keystroke and keep the old compilation alive.
/// </summary>
internal readonly record struct SourcePlace
{
    private SourcePlace(string path, TextSpan span, LinePositionSpan lines)
    {
        Path = path;
        Span = span;
        Lines = lines;
    }

    /// <summary>The file the place is in, empty when it is in no file.</summary>
    public string Path { get; }

    /// <summary>The characters of the file the place covers.</summary>
    public TextSpan Span { get; }

    /// <summary>The lines and columns the place covers, as the build output prints them.</summary>
    public LinePositionSpan Lines { get; }

    /// <summary>Where <paramref name="symbol"/> was declared, or nowhere when it was not declared in source.</summary>
    public static SourcePlace Of(ISymbol symbol) =>
        Of(symbol.Locations.Length > 0 ? symbol.Locations[0] : Location.None);

    /// <summary>The same place as <paramref name="location"/>, with nothing of its syntax tree kept.</summary>
    public static SourcePlace Of(Location location) =>
        new(location.SourceTree?.FilePath ?? "", location.SourceSpan, location.GetLineSpan().Span);

    /// <summary>The place as the compiler wants it when a diagnostic is reported.</summary>
    public Location AsLocation() => Location.Create(Path, Span, Lines);
}
