// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Quality.Tests;

/// <summary>
/// The modding guide read as the steps it tells a modder to take: every fenced block that names a file is a
/// file to write, and every <c>sh</c> block is a command to run, both in the order the page gives them. A test
/// following these is following the page itself, so a step that stops working stops the gate.
/// </summary>
internal sealed class ModdingGuide
{
    /// <summary>The folder the guide tells a modder to put the engine's packages in, as it writes it.</summary>
    public const string EnginePackagesPlaceholder = "PATH-TO-THE-ENGINE-PACKAGES";

    private const string Fence = "```";
    private const string FileMarker = " title=\"";

    private ModdingGuide(IReadOnlyList<(string Path, string Text)> files, IReadOnlyList<string> commands)
    {
        Files = files;
        Commands = commands;
    }

    /// <summary>Each file the guide writes, by its path within the mod's folder, in page order.</summary>
    public IReadOnlyList<(string Path, string Text)> Files { get; }

    /// <summary>Each command the guide gives, in page order.</summary>
    public IReadOnlyList<string> Commands { get; }

    public static string Path => System.IO.Path.Combine(Worktree.Root, "docs/modding/code-mods.md");

    public static string Text => File.ReadAllText(Path);

    public static ModdingGuide Read() => ReadPage(Path);

    /// <summary>The page at <paramref name="file"/> read the same way, for a guide that is not this one.</summary>
    public static ModdingGuide ReadPage(string file)
    {
        var files = new List<(string, string)>();
        var commands = new List<string>();
        var lines = File.ReadAllText(file).ReplaceLineEndings("\n").Split('\n');

        for (var at = 0; at < lines.Length; at++)
        {
            if (!lines[at].StartsWith(Fence, StringComparison.Ordinal))
            {
                continue;
            }

            var info = lines[at][Fence.Length..];
            var body = BlockAfter(lines, ref at);

            if (info.Contains(FileMarker, StringComparison.Ordinal))
            {
                files.Add((PathIn(info), body));
            }
            else if (string.Equals(info, "sh", StringComparison.Ordinal))
            {
                commands.AddRange(body.Split('\n', StringSplitOptions.RemoveEmptyEntries));
            }
        }

        return new ModdingGuide(files, commands);
    }

    // The lines up to the closing fence, with the trailing newline a file on disk ends with.
    private static string BlockAfter(string[] lines, ref int at)
    {
        var body = new List<string>();
        for (at++; at < lines.Length && !lines[at].StartsWith(Fence, StringComparison.Ordinal); at++)
        {
            body.Add(lines[at]);
        }

        return string.Join('\n', body) + "\n";
    }

    private static string PathIn(string info)
    {
        var from = info.IndexOf(FileMarker, StringComparison.Ordinal) + FileMarker.Length;
        return info[from..info.IndexOf('"', from)];
    }
}
