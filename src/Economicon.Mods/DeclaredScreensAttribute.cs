// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Mods;

/// <summary>
/// The screens a presentation assembly brings, written once beside the assembly's own code:
/// <c>[assembly: DeclaredScreens(typeof(FloorScreens))]</c>. It is the presentation half of
/// <see cref="Sim.DeclaredModulesAttribute"/>: the loader makes exactly these and looks at no other type of
/// the assembly, so nothing is found by scanning (design section 4.6). Each type must be a class that
/// implements <see cref="IPackScreens"/> and can be made with no arguments.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class DeclaredScreensAttribute(params Type[] screens) : Attribute
{
    /// <summary>The screen types, in the order the assembly wrote them.</summary>
    // Null when a mod wrote [DeclaredScreens(null)], which the compiler takes: an empty list is refused the
    // same way a missing declaration is, which is what that mod meant to be told.
    public IReadOnlyList<Type> Screens { get; } = screens ?? [];
}
