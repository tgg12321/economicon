// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Sim;

namespace IdleGame.Soak;

/// <summary>
/// A whole soak: every seed of a range played by every bot it was asked for, each in a world of its own.
/// A seed whose world breaks a rule is reported and the soak carries on with the next one, because a nightly
/// job that stopped at the first fault would say nothing about the fifteen seeds after it.
/// </summary>
internal static class SoakRun
{
    /// <summary>
    /// Plays the soak <paramref name="arguments"/> asks for, in the world the given modules build, and
    /// reports a row for each seed and bot. <paramref name="watching"/> is told each row as it finishes, so
    /// a long soak says where it has got to instead of going quiet for minutes.
    /// </summary>
    /// <param name="arguments">The seeds, ticks and bots the soak plays.</param>
    /// <param name="content">The content every seed's world is built from, loaded once for the soak.</param>
    /// <param name="modules">The modules every seed's world is built with, the game's own among them.</param>
    /// <param name="watching">Told each row as it finishes, or null for a soak nobody is watching.</param>
    internal static SoakReport Play(
        SoakArguments arguments,
        GameContent content,
        IModule[] modules,
        Action<PlayedSeed>? watching = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(modules);

        var played = ImmutableArray.CreateBuilder<PlayedSeed>(arguments.Seeds * arguments.Bots.Length);
        foreach (var bot in arguments.Bots)
        {
            for (var seed = arguments.FirstSeed; ; seed++)
            {
                using (var game = new SoakedSeed(content, modules, seed))
                {
                    var row = game.Play(seed, bot, arguments.Ticks);
                    played.Add(row);
                    watching?.Invoke(row);
                }

                // Counted at the end and not in the condition: a range that ends at the largest seed there
                // is would never leave a loop that had to add one past it first.
                if (seed == arguments.LastSeed)
                {
                    break;
                }
            }
        }

        return new SoakReport(
            arguments.FirstSeed, arguments.LastSeed, arguments.Ticks, played.DrainToImmutable());
    }
}
