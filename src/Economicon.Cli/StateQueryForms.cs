// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// Every form a state query takes, as <c>econ help</c> lists them, with where the form is written down. A
/// claim in a scenario file and a query of a world are written in these forms, so an agent reads them off
/// the binary rather than out of the code (.claude/rules/visibility.md).
/// </summary>
/// <param name="Forms">The forms themselves, from <see cref="Core.StateQuery.Forms"/>.</param>
/// <param name="Documented">The file in this repository that describes them.</param>
internal sealed record StateQueryForms(IReadOnlyList<string> Forms, string Documented)
{
    public static StateQueryForms OfThisBinary() =>
        new(Core.StateQuery.Forms, "docs/formats/state-query.md");
}
