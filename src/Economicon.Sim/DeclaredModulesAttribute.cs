// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The modules an assembly brings, written once beside the assembly's own code:
/// <c>[assembly: DeclaredModules(typeof(WidgetModule), typeof(TillModule))]</c>. The mod loader makes exactly
/// these and looks at no other type of the assembly, so nothing is found by scanning (design section 4.6).
/// Each type must be a class that implements <see cref="IModule"/> and can be made with no arguments; a
/// module's own numbers come from content, not from a constructor.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class DeclaredModulesAttribute(params Type[] modules) : Attribute
{
    /// <summary>The module types, in the order the assembly wrote them.</summary>
    // Null when a mod wrote [DeclaredModules(null)], which the compiler takes: an empty list is refused the
    // same way a missing declaration is, which is what that mod meant to be told.
    public IReadOnlyList<Type> Modules { get; } = modules ?? [];
}
