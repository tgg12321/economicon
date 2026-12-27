// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The live values the screen of <see cref="ModDevModeLoad"/> shows: one readout per row of the panel, moved
/// every frame, so the screen a modder's save reaches is a screen whose values are changing rather than a
/// still picture, and a frame that showed what it read a frame ago would be caught doing it.
/// </summary>
[ViewModel]
internal sealed partial class ModDevModeView
{
    /// <summary>The ID the layout file names this view model by.</summary>
    public const string Id = $"{ModDevModePack.PackId}:readouts";

    private const int ValuesHeld = 1_000;

    // Every text a readout can hold, written once: the frame that moves a value allocates nothing for it, so
    // what the pass measures is the screen and the reload and not the formatting of a number.
    private readonly ImmutableArray<string> _texts =
    [
        .. Enumerable.Range(0, ValuesHeld).Select(static at => at.ToString("00000", CultureInfo.InvariantCulture)),
    ];

    // Held rather than answered fresh: Move reads its length every frame, and an expression that built the
    // array again would allocate once a frame (.claude/rules/performance.md).
    private static readonly ImmutableArray<string> TheNames =
        [nameof(Stock), nameof(Price), nameof(Sold), nameof(Made)];

    /// <summary>What the readout widgets of the screen are bound to, one after another.</summary>
    public static ImmutableArray<string> Names => TheNames;

    [Bound]
    public partial string Stock { get; set; }

    [Bound]
    public partial string Price { get; set; }

    [Bound]
    public partial string Sold { get; set; }

    [Bound]
    public partial string Made { get; set; }

    /// <summary>Moves one of the values on, a different one from frame to frame.</summary>
    public void Move(long frame)
    {
        var text = _texts[(int)(frame % ValuesHeld)];
        switch (frame % TheNames.Length)
        {
            case 0:
                Stock = text;
                break;
            case 1:
                Price = text;
                break;
            case 2:
                Sold = text;
                break;
            default:
                Made = text;
                break;
        }
    }
}
