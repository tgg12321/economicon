// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Marks a member of a <see cref="ViewModelAttribute"/> class a screen may bind to by name. A property is a
/// value a widget reads; a method is a command a widget raises. Binding is opt-in so that a view model can
/// hold whatever else it needs, and so that a member whose type the view model has no kind for is a mistake
/// the build reports rather than a member silently left out.
/// </summary>
/// <param name="name">
/// The name screens bind to, when it is not the member's declared name. The declared name is then not one of
/// the member's names: a view model publishes exactly one name per member, so a screen written against the
/// published name keeps working when the code behind it is renamed.
/// </param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Method)]
public sealed class BoundAttribute(string? name = null) : Attribute
{
    /// <summary>The name given to the attribute, or null when the member's declared name is its name.</summary>
    public string? Name { get; } = name;
}
