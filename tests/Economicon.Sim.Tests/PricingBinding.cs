// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>What a <see cref="PricingModule"/> binds its rule values to: what a module gets right or wrong.</summary>
internal enum PricingBinding
{
    /// <summary>Each value to a column of its own type: what a module does.</summary>
    AsRegistered,

    /// <summary>Nothing, leaving the values its own rule names unbound.</summary>
    NothingAtAll,

    /// <summary>A name no module registered.</summary>
    ANameNoModuleRegistered,

    /// <summary>A fixed-point value to a whole-number column.</summary>
    AColumnOfAnotherType,

    /// <summary>A value that is true or false, which no column holds.</summary>
    ATrueOrFalseValue,

    /// <summary>One value twice.</summary>
    TheSameValueTwice,
}
