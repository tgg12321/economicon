// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// A module's version, three numbers that always print the same way: <c>1.2.3</c>. M3 hashes the module list
/// with its versions into a save's content fingerprint (design section 4.6), so a version may have only one
/// spelling, whatever culture the host runs under.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ModuleVersion(int Major, int Minor, int Patch)
{
    public override string ToString() => FormattableString.Invariant($"{Major}.{Minor}.{Patch}");
}
