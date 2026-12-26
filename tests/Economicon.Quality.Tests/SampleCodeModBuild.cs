// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The committed sample mod, built the only way it can be built: copied out of the checkout into a folder of
/// its own and restored from the packages this checkout packs, which is what a modder's folder on their own
/// disk is (work/m6-sample-mod/questions.md, A1). Every fixture that needs the built pack goes through here,
/// so the copy and the build are written once.
/// </summary>
internal static class SampleCodeModBuild
{
    /// <summary>The folder within the scratch folder the sample is copied into.</summary>
    public const string ModFolder = "SampleCodeMod";

    /// <summary>The sample's project, as a path within the scratch folder.</summary>
    public const string Project = ModFolder + "/SampleCodeMod.csproj";

    /// <summary>The folder the sample's drawing half is copied into, beside the half the simulation ticks.</summary>
    public const string ScreensFolder = ModFolder + ".Screens";

    /// <summary>That half's project, as a path within the scratch folder.</summary>
    public const string ScreensProject = ScreensFolder + "/" + ScreensFolder + ".csproj";

    // Restoring and compiling one small project against a local feed takes seconds; three minutes is the
    // allowance for a PC the owner is gaming on.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    /// <summary>
    /// Copies the committed sample into <paramref name="folder"/>, points it at the packages this checkout
    /// packs, and builds it there. Nothing of this repository sits above the copy and nothing in it reaches
    /// back in, so the SDK package and the engine packages it brings are the whole of what the build had.
    /// </summary>
    public static Task<BuildResult> InAsync(ScratchFolder folder) =>
        VariantInAsync(folder, static _ => { });

    /// <summary>
    /// The same copy and the same build as <see cref="InAsync"/>, with <paramref name="change"/> run over the
    /// copied mod folder first: a variant of the sample is the sample with one thing about it changed, so
    /// what a variant proves is proved of the mod a modder would copy and not of a fixture written to fail.
    /// </summary>
    public static async Task<BuildResult> VariantInAsync(ScratchFolder folder, Action<string> change)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(change);

        var feed = await PackedFeed.OfThisCheckoutAsync();
        folder.Write(ModRestoreSettings.FileName, ModRestoreSettings.OnlyFrom(feed));
        CopyTheSampleInto(folder.PathOf(ModFolder));
        change(folder.PathOf(ModFolder));

        return await DotnetBuild.RunAsync(folder.PathOf(Project), BuildTimeout);
    }

    /// <summary>
    /// Copies both committed halves of the sample into <paramref name="folder"/> and builds the one that
    /// draws, which builds the other with it: what comes out is the two packs a player installs, the mod's
    /// own and the one that carries its screen. The half that draws is built and not the other, because a
    /// pack with no assembly in it is a pack no program can load.
    /// </summary>
    public static async Task<BuildResult> BothHalvesInAsync(ScratchFolder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var feed = await PackedFeed.OfThisCheckoutAsync();
        folder.Write(ModRestoreSettings.FileName, ModRestoreSettings.OnlyFrom(feed));
        CopyTheSampleInto(folder.PathOf(ModFolder));
        CopyTheDrawingHalfInto(folder.PathOf(ScreensFolder));

        return await DotnetBuild.RunAsync(folder.PathOf(ScreensProject), BuildTimeout);
    }

    /// <summary>Where the build lays the pack: beside the assembly, under a plain <c>dotnet build</c>.</summary>
    public static string PackIn(ScratchFolder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return Path.Combine(folder.PathOf(ModFolder), "bin", "Debug", "net10.0", "pack");
    }

    /// <summary>Where that same build lays the pack the mod's drawing half carries.</summary>
    public static string ScreensPackIn(ScratchFolder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return Path.Combine(folder.PathOf(ScreensFolder), "bin", "Debug", "net10.0", "pack");
    }

    // The committed folder as a modder would have it: its own files, and none of the output of a build that
    // may have been run on it in the checkout.
    private static void CopyTheSampleInto(string destination) =>
        CopyTheCommittedFolder("samples/SampleCodeMod", destination);

    private static void CopyTheDrawingHalfInto(string destination) =>
        CopyTheCommittedFolder("samples/" + ScreensFolder, destination);

    private static void CopyTheCommittedFolder(string inTheCheckout, string destination)
    {
        var source = Path.Combine(Worktree.Root, inTheCheckout);
        foreach (var file in SampleCodeModTests.SourceFilesOf(source))
        {
            var copy = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }
}
