// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// Every view model the screens of one game may bind to, under the ID it was registered by. A game builds one
/// of these when it starts and hands it to its <see cref="ScreenLibrary"/>; a mod's own module registers its
/// view models through the same call, so a layout file reaches a mod's data the way it reaches the game's.
/// </summary>
public sealed class ViewModelTypes
{
    private readonly List<(NamespacedId Registrant, ViewModelType Type)> _types = [];

    /// <summary>How many view models are registered.</summary>
    public int Count => _types.Count;

    /// <summary>
    /// Takes a view model into this registry. One ID names one view model: registering an ID another
    /// registrant already used is refused, because a screen naming it could then read either.
    /// </summary>
    /// <exception cref="ArgumentException">Something is registered under that ID already.</exception>
    public void Register(NamespacedId registrant, ViewModelType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (TypeNamed(type.Id) is not null)
        {
            throw new ArgumentException(
                $"A view model is registered under '{type.Id}' already: one ID names one view model. "
                + $"'{Registrant(type.Id)}' registered it and '{registrant}' is registering it again.",
                nameof(type));
        }

        _types.Add((registrant, type));
    }

    /// <summary>
    /// The view model registered under <paramref name="id"/>, or null when nothing is: what a layout file's
    /// <c>view</c> is checked against, where naming an unregistered view model is a fault of the pack.
    /// </summary>
    internal ViewModelType? TypeNamed(NamespacedId id)
    {
        foreach (var (_, type) in _types)
        {
            if (type.Id == id)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>The registered IDs, for a message about one a file named that is not among them.</summary>
    internal string TheRegisteredIds() =>
        _types.Count == 0 ? "none" : string.Join(", ", _types.Select(registered => registered.Type.Id.ToString()));

    private NamespacedId Registrant(NamespacedId id) =>
        _types.First(registered => registered.Type.Id == id).Registrant;
}
