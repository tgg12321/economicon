// SPDX-License-Identifier: AGPL-3.0-only

using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// A content root of a test's own making holding the game's own packs with the workshop kinds patched to
/// stand a thousand workshops the moment the game opens, which is the game the frame budget is stated at
/// (work/m7-idle-game/goal.md, *Performance*).
/// </summary>
/// <remarks>
/// A copy of the packs and not a pack beside them, because the run reads its two packs from fixed places
/// under the root it is given. Patching a field of the base pack's defs is what a mod does
/// (tests/IdleGame.Tests/packs/many does the same from a pack of its own).
/// </remarks>
internal static class ACrowdedGame
{
    /// <summary>How many workshops such a game stands.</summary>
    public const int Workshops = 1_000;

    /// <summary>What the game's own pack says of every kind: one of it stands when a game opens.</summary>
    private const string OneOfAKindStanding = "\"startingCount\": 1,";

    /// <summary>What the game's own pack caps every kind at.</summary>
    private const string TheCapOnAKind = "\"mostOwned\": 120";

    /// <summary>
    /// How many of each kind stand, as the engine's own crowded fixtures divide a thousand across the chain
    /// (tests/IdleGame.Tests/packs/many).
    /// </summary>
    private static readonly int[] WorkshopsPerKind = [500, 300, 200];

    /// <summary>Lays the packs of such a game out under <paramref name="root"/>.</summary>
    public static void LaidOutUnder(string root)
    {
        var beside = IdleGameRun.BesideTheProgram;
        Copy(Path.Combine(beside, "economicon.ui"), Path.Combine(root, "economicon.ui"));
        Copy(Path.Combine(beside, "IdleGame", "pack"), Path.Combine(root, "IdleGame", "pack"));
        Copy(Path.Combine(beside, "IdleGameLook"), Path.Combine(root, "IdleGameLook"));
        Copy(Path.Combine(beside, "IdleGameScreens"), Path.Combine(root, "IdleGameScreens"));
        Copy(Path.Combine(beside, "IdleGameKeys"), Path.Combine(root, "IdleGameKeys"));
        var kinds = Path.Combine(root, "IdleGame", "pack", "defs", "workshops.json");

        // The cap rises with the count: a kind may not stand more of itself than it allows to be owned.
        var patched = File.ReadAllText(kinds).Replace(
            TheCapOnAKind,
            FormattableString.Invariant($"\"mostOwned\": {WorkshopsPerKind[0]}"),
            StringComparison.Ordinal);

        // One kind at a time, in the order the file names them, so the three come to a thousand.
        foreach (var standing in WorkshopsPerKind)
        {
            var at = patched.IndexOf(OneOfAKindStanding, StringComparison.Ordinal);
            Assert.That(at, Is.Not.Negative, "the game's pack no longer stands one workshop of each kind");
            patched = string.Concat(
                patched.AsSpan(0, at),
                FormattableString.Invariant($"\"startingCount\": {standing},"),
                patched.AsSpan(at + OneOfAKindStanding.Length));
        }

        File.WriteAllText(kinds, patched);
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }
}
