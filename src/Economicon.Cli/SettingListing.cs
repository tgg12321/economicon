// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ settings list</c> answers: every setting this binary has declared, sorted by ID, and the
/// folder the player's file for them is in.
/// </summary>
/// <param name="Folder">
/// The player's folder the settings were read out of and are written back into, or null over a served run,
/// which has no player: its settings last as long as the run.
/// </param>
/// <param name="Total">How many settings are declared, which is how many <paramref name="Settings"/> holds.</param>
/// <param name="Settings">Every declared setting, sorted by ID.</param>
internal sealed record SettingListing(string? Folder, int Total, IReadOnlyList<SettingPrinted> Settings)
{
    public string AsText() => string.Join(
        Environment.NewLine,
        Settings.Select(static setting => setting.AsText()));
}
