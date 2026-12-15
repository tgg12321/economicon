// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ call --json</c> prints when no method is named: every method a served world answers, with
/// what each takes, out of <see cref="ServedMethods.All"/>.
/// </summary>
internal sealed record MethodListing(IReadOnlyList<ServedMethod> Methods)
{
    public static MethodListing OfAServedWorld() => new(ServedMethods.All);
}
