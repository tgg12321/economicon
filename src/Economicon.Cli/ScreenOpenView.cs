// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The live values the screen of <see cref="ScreenOpenUnderLoad"/> shows: five of them, each on a fifth of the
/// screen's text widgets, and one of the five moving every frame, so the screen is built while its values
/// change and a frame that showed what it read a frame ago would be caught doing it.
/// </summary>
[ViewModel]
internal sealed partial class ScreenOpenView
{
    /// <summary>The ID a layout file names this view model by.</summary>
    public const string Id = $"{ScreenOpenPack.PackId}:readouts";

    private const int ValuesHeld = 1_000;

    // Every text a value can hold, written once: the frame that moves a value allocates nothing for it, so
    // what the pass measures is the screen and not the formatting of its numbers.
    private readonly ImmutableArray<string> _texts =
    [
        .. Enumerable.Range(0, ValuesHeld).Select(static at => at.ToString("00000", CultureInfo.InvariantCulture)),
    ];

    public ScreenOpenView()
    {
        for (var frame = 0; frame < Names.Length; frame++)
        {
            Move(frame);
        }
    }

    /// <summary>What the text widgets of the screen are bound to, one after another.</summary>
    public static ImmutableArray<string> Names =>
        [nameof(Stock), nameof(Price), nameof(Sold), nameof(Made), nameof(Owed)];

    [Bound]
    public partial string Stock { get; set; }

    [Bound]
    public partial string Price { get; set; }

    [Bound]
    public partial string Sold { get; set; }

    [Bound]
    public partial string Made { get; set; }

    [Bound]
    public partial string Owed { get; set; }

    /// <summary>What the property called <paramref name="name"/> holds now, as a screen bound to it reads it.</summary>
    public string Now(string name) =>
        TryPropertyNamed(name, out var index)
            ? Text(index)
            : throw new ArgumentException($"The readouts hold no '{name}'.", nameof(name));

    /// <summary>Moves one of the values on, a different one from frame to frame.</summary>
    public void Move(long frame)
    {
        var text = _texts[(int)(frame % ValuesHeld)];
        switch (frame % 5)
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
            case 3:
                Made = text;
                break;
            default:
                Owed = text;
                break;
        }
    }
}
