// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Mods;
using Economicon.Sim;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// What this mod's presentation assembly brings to a game that draws: the view model its layout files bind
/// to, registered under the mod's own ID, filled from the publication its simulation side registers, and the
/// bindings a screen of the mod's pack is built with. A game calls these for this mod exactly as it calls its
/// own code for its own screens; nothing in the engine names this class.
/// </summary>
public sealed class FloorScreens : IPackScreens
{
    private readonly WarmthReadings _readings =
        new(PublicationHandover<WarmthReading>.MinimumBufferCount);

    /// <summary>The view model this mod registers, which its layout files name as their screen's view.</summary>
    public static NamespacedId FloorView => new("testmod:floor-view");

    /// <summary>
    /// The view model itself, which the mod fills from the publication its simulation side registers and a
    /// game's own program holds the same way: what the mod's screens show is read from here.
    /// </summary>
    public WarmthReadings Readings => _readings;

    /// <inheritdoc />
    public NamespacedId Id { get; } = new("testmod:floor-screens");

    /// <inheritdoc />
    public void Register(ViewModelTypes views)
    {
        ArgumentNullException.ThrowIfNull(views);
        views.Register(this.Id, ViewModelType.Of<WarmthReadings>(FloorView));
    }

    /// <inheritdoc />
    public void Subscribe(World world) => _readings.Subscribe(world);

    /// <inheritdoc />
    public void TakeTheNewest() => _readings.TakeTheNewest();

    /// <inheritdoc />
    public ScreenBindings Bindings(TextLibrary texts) =>
        ScreenBindings.Of(
            ViewModelType.Of<WarmthReadings>(FloorView),
            new BoundValues<WarmthReadings>(_readings),
            text: _readings.Text,
            truth: _readings.Truth,
            rows: _readings.Rows,
            whole: _readings.Whole,
            texts: texts);
}
