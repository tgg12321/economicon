// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One reference a def file wrote: where in the def it sits, and the <c>pack:name</c> it named. Kept beside
/// the bound record because the record holds the target's dense ID alone - the number a world's state points
/// at content by (design section 4.3) - while a fault and a printed def both name the target the way the
/// file and every mod do.
/// </summary>
/// <param name="Path">
/// The field as a def file writes it and as a fault names it: a field of a nested record as
/// <c>source.from</c>, an item of a list as <c>uses[2]</c>.
/// </param>
/// <param name="Target">The <c>pack:name</c> the file wrote, whether or not the load has a def of it.</param>
internal readonly record struct BoundReference(string Path, NamespacedId Target);
