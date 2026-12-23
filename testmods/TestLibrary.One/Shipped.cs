// SPDX-License-Identifier: AGPL-3.0-only

namespace TestLibrary;

/// <summary>What this build of the library tells the mod that carries it.</summary>
public static class Shipped
{
    /// <summary>The pack whose folder this build of the library sits in.</summary>
    /// <remarks>
    /// A property and not a constant: a constant would be compiled into the mod, so the mod would answer the
    /// same whichever build of the library it was paired with and the test would prove nothing.
    /// </remarks>
    public static string Pack => "testlibone";

    /// <summary>Which build of the library this is.</summary>
    public static int Version => 1;

    /// <summary>
    /// A member the second build of the library does not have, so a mod compiled against this build and
    /// handed the other one needs something that is not there (goal m6-mod-loader, T7).
    /// </summary>
    public static string Withdrawn => "counter";
}
