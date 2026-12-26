// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The engine commit a created game pins in <c>engine-version.txt</c>. The game's CI checks the engine out
/// at that commit, so an engine that moves on never turns the game red by surprise: moving to a newer engine
/// is a commit to that one file. The pin is the commit of the engine checkout the game's own build props
/// will find beside it, which is the engine the game is being built against from its first minute.
/// </summary>
internal static class EnginePin
{
    /// <summary>
    /// What a game pins where no engine checkout can be read: the engine's newest. A game created from an
    /// <c>econ</c> published on its own, or beside a copy of the engine's files with no history, is checked
    /// against the engine's main branch until its author pins a commit of their own.
    /// </summary>
    public const string TheEnginesNewest = "main";

    /// <summary>The folder a created game's build props walk up for.</summary>
    private const string TheEnginesFolderName = "economicon";

    /// <summary>One git call that reads a commit; half a minute means git is stuck, not slow.</summary>
    private static readonly TimeSpan AskingGitTakesAtMost = TimeSpan.FromSeconds(30);

    /// <summary>
    /// What <paramref name="gameFolder"/> pins: the commit at the head of the engine checkout beside it, or
    /// <see cref="TheEnginesNewest"/> where there is no such checkout, it carries no history, or git is not
    /// on this machine.
    /// </summary>
    public static string OfTheEngineBeside(string gameFolder) =>
        TheEngineCheckoutBeside(gameFolder) is { } engine ? TheCommitAtTheHeadOf(engine) : TheEnginesNewest;

    // The engine as the created game's Directory.Build.props finds it: a folder named economicon holding the
    // engine's solution, in this folder or any above it.
    private static string? TheEngineCheckoutBeside(string gameFolder)
    {
        for (var at = new DirectoryInfo(gameFolder); at is not null; at = at.Parent)
        {
            var engine = Path.Combine(at.FullName, TheEnginesFolderName);
            if (File.Exists(Path.Combine(engine, GameStarter.TheEnginesSolution)))
            {
                return engine;
            }
        }

        return null;
    }

    private static string TheCommitAtTheHeadOf(string engine)
    {
        // git is asked only where the checkout really has history of its own. Asked inside a folder that has
        // none, git walks up and answers for whatever repository holds it, which would pin a commit of
        // something else entirely. A worktree's .git is a file, a checkout's is a folder: either counts.
        if (!Directory.Exists(Path.Combine(engine, ".git")) && !File.Exists(Path.Combine(engine, ".git")))
        {
            return TheEnginesNewest;
        }

        Printed git;
        try
        {
            git = new ChildProcess("git", ["rev-parse", "HEAD"]) { In = engine }.Run(AskingGitTakesAtMost);
        }
        catch (Exception problem) when (problem is InvalidOperationException or TimeoutException)
        {
            // No git on this machine, or a git that hung: a game is still written, pinned to the engine's
            // newest, which is what a reader without git has anyway.
            return TheEnginesNewest;
        }

        // git's output is external data like any other: a pin becomes a ref in a CI workflow, so it is read
        // for being a commit before it is written (.claude/rules/code-quality.md).
        var sha = git.StandardOutput.Trim();
        return git.ExitCode == 0 && sha.Length == 40 && sha.All(char.IsAsciiHexDigit) ? sha : TheEnginesNewest;
    }
}
