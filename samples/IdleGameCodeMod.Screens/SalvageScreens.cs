// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Mods;
using Economicon.Sim;
using Economicon.UI;

namespace IdleGameCodeMod.Screens;

/// <summary>
/// What this mod brings to a game that draws: the view model its layout file binds to, registered under the
/// mod's own ID, filled from the publication its simulation side registers, and the bindings the mod's own
/// screen is built with. A game calls these for this mod exactly as it calls its own code for its own
/// screens; nothing in the engine or the game names this class.
/// </summary>
public sealed class SalvageScreens : IPackScreens
{
    private readonly SalvageReadings _readings =
        new(PublicationHandover<HeapReading>.MinimumBufferCount);

    /// <summary>
    /// The view model this mod registers, which its layout file names as its screen's view.
    /// </summary>
    public static NamespacedId SalvageView => new("idle.code:salvage-view");

    /// <inheritdoc />
    public NamespacedId Id { get; } = new("idle.code:salvage-screens");

    /// <inheritdoc />
    public void Register(ViewModelTypes views)
    {
        ArgumentNullException.ThrowIfNull(views);
        views.Register(this.Id, ViewModelType.Of<SalvageReadings>(SalvageView));
    }

    /// <inheritdoc />
    public void Subscribe(World world) => _readings.Subscribe(world);

    /// <inheritdoc />
    public void TakeTheNewest() => _readings.TakeTheNewest();

    /// <inheritdoc />
    public ScreenBindings Bindings(TextLibrary texts) =>
        ScreenBindings.Of(
            ViewModelType.Of<SalvageReadings>(SalvageView),
            new BoundValues<SalvageReadings>(_readings),
            rows: _readings.Rows,
            texts: texts);
}
