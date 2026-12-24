// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Marks a partial class a screen binds to by name. The generator writes the lookup into it: a bound member's
/// index from its name, resolved once when a widget binds, and the kind and value of a property from that
/// index, read every frame with no string and nothing allocated. Mark each bound member <see cref="BoundAttribute"/>.
/// </summary>
/// <example>
/// <code>
/// [ViewModel]
/// internal sealed partial class WarmthView
/// {
///     [Bound]
///     public partial long Warmth { get; set; }
///
///     [Bound]
///     public void Cool() => Warmth--;
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ViewModelAttribute : Attribute;
