// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A folder of its own under the machine's temporary folder for a test of <c>econ new-game</c>, with the
/// folder the verb is told to write into one level inside it, so a test can see whether anything was written
/// outside the folder it asked for. Removed on dispose.
/// </summary>
internal sealed class NewGameFolder : IDisposable
{
    private NewGameFolder(string root) => Root = root;

    /// <summary>The folder the game's folder sits in, which the verb is never told about.</summary>
    public string Root { get; }

    /// <summary>Where the verb is told to write. Not made yet: the verb makes it.</summary>
    public string Game => Path.Combine(Root, "my-game");

    public static NewGameFolder Create()
    {
        var root = Path.Combine(Path.GetTempPath(), $"economicon-new-game-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return new NewGameFolder(root);
    }

    /// <summary>A path inside the holding folder, which the verb may be told to write into instead.</summary>
    public string PathOf(string name) => Path.Combine(Root, name);

    /// <summary>
    /// Puts a checkout named as the game's build props expect beside the game's folder, with one commit of
    /// its own, and answers that commit. It holds the engine's solution file and nothing else: what a
    /// created game reads off it is the commit its history is at.
    /// </summary>
    public string AnEngineCheckoutBeside()
    {
        var engine = PathOf("economicon");
        Directory.CreateDirectory(engine);
        File.WriteAllText(Path.Combine(engine, "Economicon.slnx"), "<Solution />");
        Git(engine, "init", "--quiet", "--initial-branch", "main");

        // A commit of its own, named here rather than taken from this machine's git configuration, which a
        // CI runner has none of.
        Git(engine, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit",
            "--quiet", "--allow-empty", "--message", "the engine beside the game");
        return Git(engine, "rev-parse", "HEAD");
    }

    private static string Git(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var git = Process.Start(start)!;
        var said = git.StandardOutput.ReadToEnd();
        var complained = git.StandardError.ReadToEnd();
        git.WaitForExit();
        Assert.That(git.ExitCode, Is.Zero, $"git {string.Join(' ', arguments)} said {said}{complained}");
        return said.Trim();
    }

    /// <summary>Everything under the holding folder, as paths from it with forward slashes.</summary>
    public string[] Everything() =>
        [.. Directory.GetFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Select(entry => Path.GetRelativePath(Root, entry).Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal)];

    /// <summary>The files the verb wrote, as paths from the game's folder with forward slashes.</summary>
    public string[] Files() =>
        Directory.Exists(Game)
            ? [.. Directory.GetFiles(Game, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(Game, file).Replace(Path.DirectorySeparatorChar, '/'))
                .Order(StringComparer.Ordinal)]
            : [];

    public string Text(string file) => File.ReadAllText(Path.Combine(Game, file));

    // Root is only ever the absolute path Create made under a name of its own under the temporary folder, so
    // this deletes nothing a test did not make.
    public void Dispose()
    {
        // git writes its objects read-only, and Windows will not delete a read-only file: a folder holding a
        // checkout this test made has to be cleared of that before it can go.
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Root, recursive: true);
    }
}
