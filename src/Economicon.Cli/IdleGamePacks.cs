// SPDX-License-Identifier: AGPL-3.0-only

extern alias idlegame;

using System.Collections.Immutable;
using idlegame::IdleGame.Run;

namespace Economicon.Cli;

/// <summary>
/// The idle game's own packs as a bench pass reads them: the files shipped beside econ, byte for byte, with
/// the game's workshop kinds patched to stand from the first tick the thousand workshops the frame budget is
/// a promise about (work/m7-idle-game/goal.md, <c>Performance</c>).
/// </summary>
/// <remarks>
/// A copy under a folder of the pass's own rather than a pack laid over the game's, because the run reads
/// each of its packs from a fixed place under the content root it is handed
/// (<see cref="IdleGameRun.BesideTheProgram"/>), and nothing committed may be written over. Patching a field
/// of the game's own defs is what a mod does.
/// </remarks>
internal static class IdleGamePacks
{
    /// <summary>The folder name every folder these packs are laid out under starts with.</summary>
    internal const string FolderPrefix = "econ-bench-idle-game";

    /// <summary>How many workshops the game the frame budget is stated at stands.</summary>
    internal const int CrowdedWorkshops = 1_000;

    // What the game's own pack says of every kind, and what it caps a kind at, which the patch rewrites.
    private const string OneOfAKindStanding = "\"startingCount\": 1,";
    private const string TheCapOnAKind = "\"mostOwned\": 120";

    // How many of each kind stand, in the order the file names them, coming to CrowdedWorkshops: the split
    // the game's own crowded fixtures use (tests/IdleGame.Tests/packs/many).
    private static readonly ImmutableArray<int> WorkshopsPerKind = [500, 300, 200];

    // The folders the run reads under a content root, each copied as it ships: the engine's navigation keys,
    // the game's own pack, the look of its yard, its screens and the keys it answers. A folder added to the
    // game's load order and left out here would leave the pass drawing a game missing a pack.
    private static readonly ImmutableArray<string> TheFolders =
        ["economicon.ui", "IdleGame/pack", "IdleGameLook", "IdleGameScreens", "IdleGameKeys"];

    /// <summary>
    /// Lays the crowded game's packs out under <paramref name="root"/> and answers where they are and whether
    /// this call had to write them (<see cref="BenchPackFixture.Written"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The game's own pack no longer stands one workshop of each kind, so the patch could not reach it.
    /// </exception>
    internal static (string Root, bool Wrote) CrowdedUnder(string root) =>
        BenchPackFixture.Written(root, FolderPrefix, TheCrowdedFiles());

    /// <summary>Where a pass of <paramref name="name"/> lays its own copy of the packs out.</summary>
    internal static string FolderFor(string name) =>
        Path.Combine(Path.GetTempPath(), FolderPrefix, name);

    /// <summary>
    /// Where a pass of <paramref name="name"/> keeps what it writes while it plays: its save slots and the
    /// player settings its window size and keys come from. Beside the packs and not under them, so what a
    /// pass writes never makes the copy of the packs differ from the one that ships and so never has them
    /// laid out again (<see cref="BenchPackFixture"/>). A pass that named neither folder would write into the
    /// folders of whoever plays on this PC (work/m7-idle-game/progress.md).
    /// </summary>
    internal static (string Saves, string Player) WritingFoldersFor(string name) =>
        (FolderFor($"{name}-saves"), FolderFor($"{name}-player"));

    private static ImmutableArray<(string Path, byte[] Bytes)> TheCrowdedFiles()
    {
        var beside = IdleGameRun.BesideTheProgram;
        var files = ImmutableArray.CreateBuilder<(string Path, byte[] Bytes)>();
        foreach (var folder in TheFolders)
        {
            var from = Path.Combine(beside, folder.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(from))
            {
                throw new InvalidOperationException(
                    $"The idle game's pack folder '{from}' is not beside econ, so no game can be drawn.");
            }

            foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                files.Add((Path.Combine(folder, Path.GetRelativePath(from, file)), File.ReadAllBytes(file)));
            }
        }

        return [.. files.Select(TheKindsPatchedIn)];
    }

    // The one file the copy changes: the kinds of workshop, each standing its share of the thousand. Every
    // other file is the bytes that ship.
    private static (string Path, byte[] Bytes) TheKindsPatchedIn((string Path, byte[] Bytes) file) =>
        file.Path.EndsWith(Path.Combine("defs", "workshops.json"), StringComparison.Ordinal)
            ? (file.Path, System.Text.Encoding.UTF8.GetBytes(Crowded(System.Text.Encoding.UTF8.GetString(file.Bytes))))
            : file;

    // The cap rises with the count: a kind may not stand more of itself than it allows to be owned.
    private static string Crowded(string kinds)
    {
        var patched = kinds.Replace(
            TheCapOnAKind,
            FormattableString.Invariant($"\"mostOwned\": {WorkshopsPerKind[0]}"),
            StringComparison.Ordinal);

        // One kind at a time, in the order the file names them, so the three come to the thousand.
        foreach (var standing in WorkshopsPerKind)
        {
            var at = patched.IndexOf(OneOfAKindStanding, StringComparison.Ordinal);
            if (at < 0)
            {
                throw new InvalidOperationException(
                    "The idle game's pack no longer stands one workshop of each kind, so the bench cannot "
                        + $"patch it to stand {CrowdedWorkshops}.");
            }

            patched = string.Concat(
                patched.AsSpan(0, at),
                FormattableString.Invariant($"\"startingCount\": {standing},"),
                patched.AsSpan(at + OneOfAKindStanding.Length));
        }

        return patched;
    }
}
