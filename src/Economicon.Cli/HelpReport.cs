// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ help --json</c> prints: which engine this binary is, every verb it has with its options and
/// exit codes, and the file formats it reads and writes with their format versions. It is built from
/// <see cref="Verbs.All"/>, the same table <see cref="Program"/> dispatches by.
/// </summary>
internal sealed record HelpReport(
    string Engine,
    int ContractVersion,
    IReadOnlyList<CommandVerb> Verbs,
    IReadOnlyList<FileFormat> Formats,
    StateQueryForms StateQuery)
{
    public static HelpReport OfThisBinary() => new(
        EngineInfo.Name,
        EngineInfo.ContractVersion,
        Cli.Verbs.All,
        Cli.Verbs.Formats,
        StateQueryForms.OfThisBinary());
}
