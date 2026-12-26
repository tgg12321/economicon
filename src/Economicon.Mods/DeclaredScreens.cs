// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Mods;

/// <summary>
/// One screens type a presentation assembly declares: the name the declaration gave it, for a fault to name,
/// and a way to make it. Making it is a pack's own code running, so nothing here calls <paramref name="New"/>
/// until a host has listed what it loaded.
/// </summary>
/// <param name="Name">The type's full name, as a fault about it names it.</param>
/// <param name="New">Makes the screens, which may throw whatever the pack's own constructor throws.</param>
public readonly record struct DeclaredScreens(string Name, Func<IPackScreens> New);
