// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Cli;

namespace Mercator.Quality.Tests;

/// <summary>
/// An econ of this checkout's own HEAD built in Release, for the tests that have econ measure something: it
/// refuses to in a build that was not optimised, and these tests run in Debug too. One build serves every fixture
/// that only runs it; <see cref="BaseBuildCacheTests"/>, which tests the making of one, makes its own.
/// </summary>
internal static class OptimisedEcon
{
    /// <summary>
    /// A cold base build measured 4.0 s on the owner's PC inside the agent job (work/bench-ab/progress.md, T5).
    /// Two minutes is for a machine that has to restore packages first.
    /// </summary>
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    private static readonly string Folder =
        Path.Combine(TempFolder.Path, "mercator-optimised-econ", Guid.NewGuid().ToString("N"));

    // The fixtures that run it do so in parallel, and whichever asks first has it built.
    private static readonly Lazy<Task<string>> OneBuild = new(BuildAsync);

    /// <summary>The path of its assembly, built on the first call of the run.</summary>
    public static Task<string> OfHeadAsync() => OneBuild.Value;

    /// <summary>Removes the build at the end of the run; nothing at all if no fixture asked for one.</summary>
    public static void Release()
    {
        if (Directory.Exists(Folder))
        {
            FolderRemoval.Delete(Folder);
        }
    }

    private static async Task<string> BuildAsync()
    {
        using var turn = await BuildTurns.ForABuild.TakeAsync();
        return new BaseBuildCache(Worktree.Root, Folder, BuildTimeout).Of("HEAD").Econ;
    }
}
