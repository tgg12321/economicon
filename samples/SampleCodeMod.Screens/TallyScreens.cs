// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Mods;
using Economicon.Sim;
using Economicon.UI;

namespace SampleCodeMod.Screens;

/// <summary>
/// What this mod brings to a program that draws: the view model its layout file binds to, registered under
/// the mod's own ID, filled from the publication its simulation half registers, and the bindings the mod's
/// own screen is built with. A program calls these for this mod exactly as it calls its own code for its own
/// screens; nothing in the engine or in the sample it extends names this class.
/// </summary>
public sealed class TallyScreens : IPackScreens
{
    private readonly TallyReadings _readings = new(PublicationHandover<PartReading>.MinimumBufferCount);

    /// <summary>The view model this mod registers, which its layout file names as its screen's view.</summary>
    public static NamespacedId TallyView => new("sample.code:tally-view");

    /// <summary>
    /// What these screens call themselves, under the ID of the pack that carries this assembly: the loader
    /// refuses a screens object whose ID is outside its own pack, so a mod can never register under another
    /// pack's name. The widgets and the view model below are the mod's own namespace, which this pack
    /// declares a dependency on.
    /// </summary>
    public NamespacedId Id { get; } = new("sample.code.screens:tally-screens");

    /// <inheritdoc />
    public void Register(ViewModelTypes views)
    {
        ArgumentNullException.ThrowIfNull(views);
        views.Register(this.Id, ViewModelType.Of<TallyReadings>(TallyView));
    }

    /// <inheritdoc />
    public void Subscribe(World world) => _readings.Subscribe(world);

    /// <inheritdoc />
    public void TakeTheNewest() => _readings.TakeTheNewest();

    /// <summary>
    /// The bindings the mod's screen is built with. Its words are written in its layout file, as the words of
    /// the screen it is reached from are, so there is nothing for it to read out of <paramref name="texts"/>.
    /// </summary>
    public ScreenBindings Bindings(TextLibrary texts) =>
        ScreenBindings.Of(
            ViewModelType.Of<TallyReadings>(TallyView),
            new BoundValues<TallyReadings>(_readings),
            rows: _readings.Rows);
}
