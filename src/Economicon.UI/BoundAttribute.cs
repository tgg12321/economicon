// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Marks a member of a <see cref="ViewModelAttribute"/> class a screen may bind to by name. A property is a
/// value a widget reads; a method is a command a widget raises. Binding is opt-in so that a view model can
/// hold whatever else it needs, and so that a member whose type the view model has no kind for is a mistake
/// the build reports rather than a member silently left out.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Method)]
public sealed class BoundAttribute : Attribute;
