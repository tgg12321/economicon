// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What kind of value one argument of a served method carries, which is what tells a client how to write it
/// into a request's params and what the host reads back out.
/// </summary>
internal enum ServedArgumentKind
{
    /// <summary>A JSON number with no fraction, read as a 64-bit integer: a tick, a column.</summary>
    WholeNumber,

    /// <summary>A JSON string: a <c>pack:name</c> id, a path.</summary>
    Text,
}
