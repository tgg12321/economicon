// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>
/// The def type the binder tests bind, registered the way a game, a sample pack or a mod registers one: the
/// record type and the source-generated metadata of the assembly that declares it, under its type ID.
/// </summary>
internal static class Things
{
    /// <summary>The type ID <see cref="ThingDef"/> is registered under.</summary>
    public static readonly NamespacedId Type = new("sample:thing");

    /// <summary>The ID of the def the binder tests bind, as its file would name it.</summary>
    public static readonly NamespacedId Id = new("sample:thing-001");

    /// <summary>A registry that knows <see cref="ThingDef"/> and nothing else.</summary>
    public static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        registry.Add<ThingDef>(Type, ThingDefs.Default);
        return registry;
    }
}
