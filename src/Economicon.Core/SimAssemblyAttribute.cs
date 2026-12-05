// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Marks a simulation assembly with its determinism tier. The build writes it on every assembly whose project
/// sets <c>&lt;EconomiconSimTier&gt;</c> (quality/Economicon.props); it is never written by hand.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class SimAssemblyAttribute(SimTier tier) : Attribute
{
    public SimTier Tier { get; } = tier;
}
