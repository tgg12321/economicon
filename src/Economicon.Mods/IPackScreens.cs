// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Mods;

/// <summary>
/// The interface one pack's presentation assembly brings: the view model its layout files bind to, where that
/// view model's numbers come from, and the bindings a screen of this pack is built with. A game calls these
/// for a mod's screens exactly as it calls its own code for its own, so a screen written in a pack reaches a
/// mod's data the way the game's screens reach the game's.
/// </summary>
public interface IPackScreens
{
    /// <summary>
    /// What these screens call themselves, <c>pack:name</c> under their own pack's ID, which is what the view
    /// models they register are registered by.
    /// </summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// Takes this pack's view models into the registry the game's screens are checked against, before the
    /// content load that reads the layout files naming them.
    /// </summary>
    public void Register(ViewModelTypes views);

    /// <summary>
    /// Subscribes to the publications of <paramref name="world"/> these screens read, as the game's own
    /// readings subscribe to the game's: nothing here reads live simulation state (design section 4.2).
    /// </summary>
    public void Subscribe(World world);

    /// <summary>
    /// Takes the newest publication the simulation handed over into the view model, which a host calls once
    /// a frame before it draws. Allocates nothing: it is on the frame path.
    /// </summary>
    public void TakeTheNewest();

    /// <summary>
    /// The bindings a screen of this pack is built with, of the view model it registered, reading its
    /// wordings out of <paramref name="texts"/>. Called once per opening of a screen, off the frame thread.
    /// </summary>
    public ScreenBindings Bindings(TextLibrary texts);
}
