// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// A game started with the interface at a chosen size, in saves of its own, whose screen is read back as the
/// tree an agent reads. The window is the one that holds the whole panel at that size and no more, so the
/// layout loses no pixel to rounding and every widget the screen holds is laid out.
/// </summary>
internal sealed class AGameAtAnInterfaceSize : IDisposable
{
    /// <summary>The panel every screen of the pack is written at, in logical units.</summary>
    private const int PanelWidth = 420;

    private const int PanelHeight = 620;

    private readonly SavesOfItsOwn _saves = new();

    public void Dispose() => _saves.Dispose();

    /// <summary>
    /// Starts the game at that interface size with those mods, opens that screen and answers what the run
    /// reported of it. The size is written into the settings file the run reads at start-up, so it is the
    /// size a player already chose rather than one changed while the game runs.
    /// </summary>
    internal string Reported(string screen, ImmutableArray<string> mods, int percent)
    {
        WriteTheInterfaceSize(percent);
        var (width, height) = (PanelWidth * percent / 100, PanelHeight * percent / 100);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            [
                "--ticks", "2",
                "--size", $"{width}x{height}",
                "--screen", screen,
                "--saves", _saves.Folder,
                "--player-folder", _saves.Player,
                .. mods.SelectMany(mod => new[] { "--mod", mod }),
            ],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        return output.ToString();
    }

    private void WriteTheInterfaceSize(int percent)
    {
        Directory.CreateDirectory(_saves.Player);
        File.WriteAllText(
            Path.Combine(_saves.Player, "settings.json"),
            $$"""
            {
              "formatVersion": 1,
              "settings": {
                "economicon:interface-scale": {{percent.ToString(CultureInfo.InvariantCulture)}}
              }
            }

            """);
    }
}
