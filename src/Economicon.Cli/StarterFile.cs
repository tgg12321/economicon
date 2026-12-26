// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;

namespace Economicon.Cli;

/// <summary>
/// One file of the starter: the template that travels inside the binary and the path a created game holds it
/// at. The two are named apart because a template cannot be committed under the path it is written to -
/// <c>quality/protected-paths.txt</c> matches those names wherever they sit, and the engine's own build and
/// tests would pick up a committed project or build file as one of the repository's own (progress.md, T1).
/// </summary>
/// <param name="Template">
/// The template's file name under <c>starter/</c> in this project, or null where the file is no template at
/// all but the engine commit the created game pins (<see cref="EnginePin"/>): that one is read off the engine
/// beside the game, so it cannot travel inside the binary.
/// </param>
/// <param name="Path">Where the created game holds it, as a path from the game's folder.</param>
internal sealed record StarterFile(string? Template, string Path)
{
    private static readonly Assembly TheBinary = typeof(StarterFile).Assembly;

    /// <summary>
    /// What a created game holds this file at: the template's text, read from the binary itself, or the
    /// engine commit for the one file that pins it. An embedded resource travels wherever <c>econ</c> was
    /// published, so a created game needs no checkout of the engine to be written from.
    /// </summary>
    /// <param name="enginePin">The engine commit the game pins, for the one file that holds it.</param>
    public string Text(string enginePin)
    {
        // A line of its own, because a shell reading the pin and a person reading it both expect one.
        if (Template is null)
        {
            return enginePin + '\n';
        }

        var name = $"starter/{Template}";
        using var stream = TheBinary.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"This build of econ carries no starter template '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
