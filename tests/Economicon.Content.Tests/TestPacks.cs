// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content.Tests;

/// <summary>
/// Writes a pack of def files into a test folder and opens it the way a game opens one: a manifest and the
/// files, through <see cref="PackSet.Open"/> and nothing else, so what a test loads is what a modder's own
/// pack would get.
/// </summary>
internal static class TestPacks
{
    /// <summary>One pack, opened as a set of one.</summary>
    internal static PackSet Opened(TestFolder folder, string name, params (string Path, string Text)[] files) =>
        PackSet.Open([PackAt(folder, name, null, files)]);

    /// <summary>
    /// A pack written into the folder, with the dependency handed in if it has one, and where it was written.
    /// </summary>
    internal static string PackAt(
        TestFolder folder, string name, string? dependency, params (string Path, string Text)[] files)
    {
        ArgumentNullException.ThrowIfNull(folder);

        folder.Write($"{name}/{PackManifest.FileName}", $$"""
            {
              "id": "{{name}}",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": [{{(dependency is null ? string.Empty : $"\"{dependency}\"")}}]
            }
            """);
        foreach (var file in files)
        {
            folder.Write($"{name}/{file.Path}", file.Text);
        }

        return folder.PathOf(name);
    }
}
