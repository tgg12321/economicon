// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace SampleBasePack;

/// <summary>
/// A synthetic base pack: the first content pack, loaded through the same public calls a mod's pack is. Its
/// defs mean nothing - they exist so that every part of loading content has something of every shape to work
/// on (design section 12).
/// </summary>
public static class BasePack
{
    /// <summary>The def type of <see cref="ThingDef"/>, as a def file names it.</summary>
    public static readonly NamespacedId ThingType = new("sample:thing");

    /// <summary>The def type of <see cref="GroupDef"/>, as a def file names it.</summary>
    public static readonly NamespacedId GroupType = new("sample:group");

    /// <summary>The thing whose own formula the pack writes, which is the first row of the pack's store.</summary>
    public static readonly NamespacedId FirstThing = new("sample:thing-001");

    /// <summary>The thing whose modifier and effect the pack writes, the second row of that store.</summary>
    public static readonly NamespacedId SecondThing = new("sample:thing-002");

    /// <summary>
    /// Where the pack's own files are: beside the binaries, as a game's content pack ships, under the path
    /// it has in the repository so that one relative path from a scenario file reaches it in both.
    /// </summary>
    public static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleBasePack", "pack");

    /// <summary>
    /// Registers this pack's def types, through the one public call the engine's own def types and a mod's go
    /// through.
    /// </summary>
    public static void Register(DefTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Add<ThingDef>(ThingType, SampleDefs.Default);
        registry.Add<GroupDef>(GroupType, SampleDefs.Default);
    }
}
