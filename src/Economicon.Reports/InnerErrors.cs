// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.ObjectModel;

namespace Economicon.Reports;

/// <summary>The errors inside one error, which a report writes out and walks for the mod a crash came from.</summary>
internal static class InnerErrors
{
    /// <summary>
    /// The errors <paramref name="error"/> holds, in the order a report names them. A faulted task hands
    /// every failure over as one <see cref="AggregateException"/>; everything else has at most one.
    /// </summary>
    internal static ReadOnlyCollection<Exception> Of(Exception error) => error switch
    {
        AggregateException many => many.InnerExceptions,
        { InnerException: { } one } => new ReadOnlyCollection<Exception>([one]),
        _ => ReadOnlyCollection<Exception>.Empty,
    };
}
