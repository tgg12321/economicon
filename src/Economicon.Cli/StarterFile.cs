// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;

namespace Economicon.Cli;

/// <summary>
/// One file of the starter: the template that travels inside the binary and the path a created game holds it
/// at. The two are named apart because a template cannot be committed under the path it is written to -
/// <c>quality/protected-paths.txt</c> matches those names wherever they sit, and the engine's own build and
/// tests would pick up a committed project or build file as one of the repository's own (progress.md, T1).
/// </summary>
/// <param name="Template">The template's file name under <c>starter/</c> in this project.</param>
/// <param name="Path">Where the created game holds it, as a path from the game's folder.</param>
internal sealed record StarterFile(string Template, string Path)
{
    private static readonly Assembly TheBinary = typeof(StarterFile).Assembly;

    /// <summary>
    /// The template's text, read from the binary itself. An embedded resource travels wherever
    /// <c>econ</c> was published, so a created game needs no checkout of the engine to be written from.
    /// </summary>
    public string Text()
    {
        var name = $"starter/{Template}";
        using var stream = TheBinary.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"This build of econ carries no starter template '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
