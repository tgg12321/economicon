// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Mods;
using Economicon.Sim;
using Economicon.UI;

namespace TestMod.ScreensThrow;

/// <summary>
/// Screens of a pack that cannot be made at all: the constructor throws from the mod's own code, which is the
/// first line of a pack's presentation code a host runs. Nothing below the constructor is ever reached.
/// </summary>
public sealed class ScreensThatWillNotOpen : IPackScreens
{
    /// <summary>Throws, as a modder's own faulty constructor does.</summary>
    /// <exception cref="InvalidOperationException">Always.</exception>
    public ScreensThatWillNotOpen() =>
        throw new InvalidOperationException("the screens would not open");

    /// <inheritdoc />
    public NamespacedId Id => new("testscreensthrow:screens");

    /// <inheritdoc />
    public void Register(ViewModelTypes views) => throw new NotSupportedException();

    /// <inheritdoc />
    public void Subscribe(World world) => throw new NotSupportedException();

    /// <inheritdoc />
    public void TakeTheNewest() => throw new NotSupportedException();

    /// <inheritdoc />
    public ScreenBindings Bindings(TextLibrary texts) => throw new NotSupportedException();
}
