// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The base builds of one repository, one folder per commit, made on demand: a commit-ish is resolved to its
/// sha, a throwaway worktree is checked out at it, <c>src/Economicon.Cli</c> is built there in Release, and
/// the build is kept under the sha so the next comparison against the same commit builds nothing
/// (goal.md, *Risks and unknowns*).
/// </summary>
/// <param name="Repository">
/// The folder to ask git in: the checkout whose history <c>--against</c> names a commit of.
/// </param>
/// <param name="Folder">
/// Where the builds are kept, one sub-folder per sha. Outside every checkout, so a build never writes inside
/// a tree a gate is walking and so every worktree of the repository shares what has been built
/// (work/bench-ab/progress.md, T5).
/// </param>
/// <param name="BuildTimeout">
/// How long one git call or one base build may take before it is stopped. It has to cover a build that
/// restores its packages first.
/// </param>
public sealed record BaseBuildCache(string Repository, string Folder, TimeSpan BuildTimeout)
{
    /// <summary>What the build of src/Economicon.Cli is named, under the configuration it is built in.</summary>
    private const string EconAssembly = "econ.dll";

    private const string Configuration = "Release";

    /// <summary>
    /// Of the build's own error lines, how many a message carries. An error is the one thing a reader needs
    /// and a broken build can print hundreds (.claude/rules/visibility.md).
    /// </summary>
    private const int MostErrorLinesCarried = 20;

    /// <summary>
    /// The base build of <paramref name="commitish"/>, built now if this folder does not have it yet.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Git does not know <paramref name="commitish"/> as a commit. Nothing was built.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The commit is a commit but its build could not be made: git could not check it out, the build failed,
    /// or it produced no econ.
    /// </exception>
    public BaseBuild Of(string commitish)
    {
        // The sha first and before anything is created: a commit-ish nothing can be built from is the
        // caller's mistake, not a half-made folder.
        var sha = ShaOf(commitish);
        var econ = Path.Combine(Folder, sha, EconAssembly);
        return File.Exists(econ)
            ? new BaseBuild(sha, econ, Built: false)
            : new BaseBuild(sha, Build(sha), Built: true);
    }

    private string ShaOf(string commitish)
    {
        // ^{commit} makes git refuse a tag or a tree that is not one, so what comes back is always a commit
        // a worktree can be checked out at.
        var git = Git("rev-parse", "--verify", "--end-of-options", $"{commitish}^{{commit}}");
        if (git.ExitCode != 0)
        {
            throw new ArgumentException(
                $"'{commitish}' is not a commit that the repository at '{Repository}' knows. Nothing was "
                + $"built. git said {git.OnBothStreams}.",
                nameof(commitish));
        }

        var sha = git.StandardOutput.Trim();

        // The sha becomes a folder name, so it is read for being one: git's output is this engine's external
        // data like any other (.claude/rules/code-quality.md).
        return sha.Length > 0 && sha.All(char.IsAsciiHexDigit)
            ? sha
            : throw new InvalidOperationException(
                $"git resolved '{commitish}' to '{sha}', which is not a commit sha. Nothing was built.");
    }

    // Each build gets a worktree of its own under a name no other run can be using, so two comparisons that
    // want the same commit at the same time never build in one folder: two builds that share one obj/ leave
    // one of them failing on the econ.dll the other is writing (work/bench-ab/progress.md, T5). Whichever
    // finishes first puts its build under the sha with a single rename; the other finds the name taken and
    // uses what is there, so a half-written build is never visible.
    private string Build(string sha)
    {
        Directory.CreateDirectory(Folder);
        var worktree = Path.Combine(Folder, $"building-{Guid.NewGuid():N}");
        try
        {
            CheckOut(sha, worktree);
            return Kept(BuiltIn(worktree, sha), Path.Combine(Folder, sha));
        }
        finally
        {
            Remove(worktree);
        }
    }

    private void CheckOut(string sha, string worktree)
    {
        // --detach: the worktree is thrown away, so it takes no branch with it and leaves no branch behind.
        var git = Git("worktree", "add", "--detach", "--quiet", worktree, sha);
        if (git.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"The commit {sha} could not be checked out at '{worktree}': git exited {git.ExitCode} and "
                + $"said {git.OnBothStreams}.");
        }
    }

    // The folder the build put its output in, which is the whole build and not only the assembly: econ reads
    // its runtime configuration and its dependencies from beside itself.
    private string BuiltIn(string worktree, string sha)
    {
        var project = Path.Combine(worktree, "src", "Economicon.Cli", "Economicon.Cli.csproj");
        var build = new ChildProcess(
            "dotnet",
            ["build", project, "--configuration", Configuration, "--nologo", "--verbosity:quiet"])
        {
            In = worktree,
            WithoutMsBuildNodeReuse = true,
        };

        var printed = Run(build);
        if (printed.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"The build of {sha} at '{worktree}' failed: dotnet exited {printed.ExitCode}. Command: "
                + $"{build.CommandLine}. Its errors:{Environment.NewLine}{ErrorsIn(printed)}"
                + $"{Environment.NewLine}PROBE cli {Assets(worktree, "Economicon.Cli")}"
                + $"{Environment.NewLine}PROBE core {Assets(worktree, "Economicon.Core")}");
        }

        // The framework the base commit built for is the base commit's business, so it is read off the build
        // rather than assumed: there is one econ under bin/<configuration> and it is in that framework's folder.
        var bin = Path.Combine(worktree, "src", "Economicon.Cli", "bin", Configuration);
        var assemblies = Directory.Exists(bin)
            ? Directory.GetFiles(bin, EconAssembly, SearchOption.AllDirectories)
            : [];
        return assemblies.Length == 1
            ? Path.GetDirectoryName(assemblies[0])!
            : throw new InvalidOperationException(
                $"The build of {sha} at '{worktree}' succeeded but left {assemblies.Length} {EconAssembly} "
                + $"under '{bin}', not one. Command: {build.CommandLine}.");
    }

    // One rename, so the folder under the sha either is not there or is a build that finished. A rename onto
    // a name that is already taken fails, which is how a comparison that lost the race to build the same
    // commit finds out it has nothing to do.
    private static string Kept(string built, string underTheSha)
    {
        try
        {
            Directory.Move(built, underTheSha);
        }
        catch (IOException) when (Directory.Exists(underTheSha))
        {
            // Another run built the same commit while this one was building it. Its build is the one that is
            // kept; this one goes with the worktree it was made in.
        }

        var econ = Path.Combine(underTheSha, EconAssembly);
        return File.Exists(econ)
            ? econ
            : throw new InvalidOperationException(
                $"The build kept at '{underTheSha}' has no {EconAssembly}.");
    }

    // git takes the worktree's folder and its registration away together. A plain delete would leave the
    // registration in the git dir every worktree of the repository shares, and git then refuses to check
    // anything out at that path again (work/bench-ab/progress.md, T5).
    private void Remove(string worktree)
    {
        if (!Directory.Exists(worktree))
        {
            return;
        }

        // --force: the build it was made for left its output and its obj/ behind, which git counts as changes.
        var git = Git("worktree", "remove", "--force", worktree);
        if (git.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"The throwaway worktree at '{worktree}' could not be removed: git exited {git.ExitCode} and "
                + $"said {git.OnBothStreams}.");
        }
    }

    private Printed Git(params string[] arguments) =>
        Run(new ChildProcess("git", arguments) { In = Repository });

    private Printed Run(ChildProcess child)
    {
        try
        {
            return child.Run(BuildTimeout);
        }
        catch (TimeoutException stuck)
        {
            throw new InvalidOperationException(
                $"Making a base build took longer than {BuildTimeout} and was stopped. Command: "
                + $"{child.CommandLine}.",
                stuck);
        }
    }

    // Temporary, for T14: what the restore wrote for a project whose build then failed. CI's macOS job is the
    // only place a base build fails, and only the failing build itself can say whether its restore named the
    // package the compiler could not find.
    private static string Assets(string worktree, string project)
    {
        const string package = "Microsoft.Extensions.Logging.Abstractions";
        var assets = Path.Combine(worktree, "src", project, "obj", "project.assets.json");
        if (!File.Exists(assets))
        {
            return "has no assets file";
        }

        var written = File.ReadAllText(assets);
        var core = written.IndexOf("Economicon.Core/1.0.0", StringComparison.Ordinal);
        return $"assets name the package: {written.Contains(package, StringComparison.Ordinal)}, bytes "
            + $"{written.Length}, at the core entry: "
            + (core < 0 ? "none" : written.Substring(core, Math.Min(500, written.Length - core)));
    }

    // The build's own error lines, each once: the console logger prints an error where it happened and again
    // in its summary.
    private static string ErrorsIn(Printed printed)
    {
        var errors = (printed.StandardOutput + Environment.NewLine + printed.StandardError)
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Contains(": error ", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (errors.Length == 0)
        {
            return $"none it named as errors. It printed on {printed.OnBothStreams}.";
        }

        var carried = string.Join(Environment.NewLine, errors.Take(MostErrorLinesCarried));
        return errors.Length <= MostErrorLinesCarried
            ? carried
            : $"{carried}{Environment.NewLine}and {errors.Length - MostErrorLinesCarried} more errors.";
    }
}
