// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ settings read</c>, <c>set</c> and <c>reset</c> answer: the one setting as it now stands, and
/// whether the player's file was written. Reading writes nothing, so a tool can tell a look from a change.
/// </summary>
/// <param name="Folder">
/// The player's folder the setting was read out of and written back into, or null over a served run, which
/// has no player: its settings last as long as the run.
/// </param>
/// <param name="Setting">The setting as it stands after the call.</param>
/// <param name="Saved">Whether this call wrote the player's file.</param>
internal sealed record SettingAnswer(string? Folder, SettingPrinted Setting, bool Saved)
{
    public string AsText() => Setting.AsText();
}
