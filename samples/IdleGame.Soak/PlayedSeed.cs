// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Soak;

/// <summary>
/// What one seed played by one bot came to. Everything a reader needs to tell a pass that played from one
/// that stopped early, and to compare two passes of the same seed: the figures the run reached, how often
/// its rules were checked, the state it ended on, and the rule it broke where it broke one.
/// </summary>
/// <param name="Seed">The world seed this row played.</param>
/// <param name="Bot">The bot that played it.</param>
/// <param name="TicksPlayed">How many ticks it played, which is fewer than asked for when a rule broke.</param>
/// <param name="Restarts">How many times the run was started over, on every restart the content holds.</param>
/// <param name="CommandsRefused">How many commands the run's ticks refused in all.</param>
/// <param name="InvariantChecks">How many times the world checked its rules over the run.</param>
/// <param name="PeakCoins">The most coins the game held at once.</param>
/// <param name="PeakStock">The most units of one good it held at once.</param>
/// <param name="FinalStateHash">The state the run ended on, as the world's own hash of it.</param>
/// <param name="Broken">The rule the run broke, or null where it broke none.</param>
internal sealed record PlayedSeed(
    ulong Seed,
    string Bot,
    long TicksPlayed,
    long Restarts,
    long CommandsRefused,
    long InvariantChecks,
    long PeakCoins,
    long PeakStock,
    ulong FinalStateHash,
    BrokenRule? Broken);
