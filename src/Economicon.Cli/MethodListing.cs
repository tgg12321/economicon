// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ call --json</c> prints when no method is named: every method a client may ask for, with
/// what each takes, out of <see cref="ServedMethods.All"/>.
/// </summary>
internal sealed record MethodListing(IReadOnlyList<ConsoleEntry> Methods)
{
    public static MethodListing OfTheControlApi() => new(ServedMethods.All);
}
