// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// How the stand-in mod brings a kind of content: one call to the public registry, which is the only way the
/// engine learns a def type, and the same call the engine's own sample content makes. Nothing in the engine
/// names this class; whoever starts a load registers it.
/// </summary>
public static class WidgetPack
{
    /// <summary>The def type of <see cref="WidgetDef"/>, as a def file names it.</summary>
    public static readonly NamespacedId WidgetType = new("testmod:widget");

    /// <summary>The first widget the mod's own pack declares, which its code knows by ID.</summary>
    public static readonly NamespacedId FirstWidget = new("testmod:widget-001");

    /// <summary>The second widget the mod's own pack declares.</summary>
    public static readonly NamespacedId SecondWidget = new("testmod:widget-002");

    /// <summary>
    /// Registers this mod's def types, through the one public call the engine's own def types go through.
    /// </summary>
    public static void Register(DefTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Add<WidgetDef>(WidgetType, WidgetDefs.Default);
    }
}
