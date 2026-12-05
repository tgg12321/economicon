// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The determinism guarantee a simulation assembly is built to (design section 5). The member names are the
/// values a project gives <c>&lt;EconomiconSimTier&gt;</c>.
/// </summary>
public enum SimTier
{
    /// <summary>Lockstep: bit-identical across OS, CPU, JIT and AOT, and thread count.</summary>
    L,

    /// <summary>Authority: identical across runs and thread counts on the same binary and CPU family.</summary>
    A,
}
