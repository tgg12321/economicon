// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One argument a served method's request must carry. The same declaration is what <c>econ call</c> prints,
/// what it reads from the command line as <c>--&lt;name&gt; &lt;value&gt;</c> and what the host reads out of
/// the request, so the three cannot drift apart.
/// </summary>
/// <param name="Name">The member name the request's params holds, and the option name on the command line.</param>
/// <param name="Kind">The kind of value it carries.</param>
/// <param name="Means">What the method does with it, in one line.</param>
internal sealed record ServedArgument(string Name, ServedArgumentKind Kind, string Means);
