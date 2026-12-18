// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>What <see cref="PricingModule"/> does with the effects its pack writes.</summary>
internal enum PricingEffects
{
    /// <summary>The pack writes no effects and the module adds no system to apply them.</summary>
    NoneAtAll,

    /// <summary>The effects are applied by a system that declared the write of the store they change.</summary>
    AsItsSystemDeclared,

    /// <summary>The same, by a system that declared only to read that store.</summary>
    WithoutDeclaringTheWrite,

    /// <summary>
    /// The effects a declaring system applies, with one more whose rule divides by zero on every row the
    /// conditional add reached: what a rule failing in a tick looks like.
    /// </summary>
    AndOneThatFails,
}
