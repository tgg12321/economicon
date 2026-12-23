// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Analyzers;

/// <summary>
/// One bound command, read down to the two names the generated lookup needs: the name a screen binds to and
/// the method to call. A struct rather than a record, for the reason <see cref="BoundColumn"/> gives.
/// </summary>
internal readonly struct BoundCommand(string name, string member)
{
    /// <summary>The name the command is bound under, which is what a button asks for.</summary>
    public string Name => name;

    /// <summary>The method's own name in C#, which giving the command calls.</summary>
    public string Member => member;
}
