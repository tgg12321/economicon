// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// One argument a console entry's request must carry, as a value a module declares beside its own IDs. The
/// same declaration is what <c>econ call</c> prints,
/// what it reads from the command line as <c>--&lt;name&gt; &lt;value&gt;</c> and what the host reads out of
/// the request, so the three cannot drift apart.
/// </summary>
/// <param name="Name">The member name the request's params holds, and the option name on the command line.</param>
/// <param name="Kind">The kind of value it carries.</param>
/// <param name="Means">What the entry does with it, in one line.</param>
/// <param name="Optional">
/// Whether a request may leave it out, in which case the entry falls back to what it says in
/// <paramref name="Means"/>. <c>econ call</c> prints an optional argument in brackets and passes it on only
/// when it was given.
/// </param>
public readonly record struct ConsoleArgument(
    string Name,
    ConsoleArgumentKind Kind,
    string Means,
    bool Optional = false);
