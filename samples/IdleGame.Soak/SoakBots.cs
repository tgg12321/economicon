// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Soak;

/// <summary>
/// The bots a soak may play a seed with, named as a command line and a report name them. The game ships two
/// and they are code, not content, so this is the one place that turns a name into a player.
/// </summary>
internal static class SoakBots
{
    /// <summary>The bot that plays as well as a simple rule can and starts the run over when it may.</summary>
    public const string Greedy = "greedy";

    /// <summary>The bot that asks for anything at all, so the game is held to its refusals too.</summary>
    public const string Random = "random";

    /// <summary>Both bots, in the order a soak that names none plays them.</summary>
    public static string[] All => [Greedy, Random];

    /// <summary>Whether <paramref name="name"/> is a bot the game ships.</summary>
    public static bool Ships(string name) =>
        string.Equals(name, Greedy, StringComparison.Ordinal)
        || string.Equals(name, Random, StringComparison.Ordinal);
}
