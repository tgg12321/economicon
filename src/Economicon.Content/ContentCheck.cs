// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// A loading stage after binding, attached to a <see cref="ContentLoad"/>: resolving the references the bound
/// defs hold, and the checks across defs after that. It reports what it finds the way every stage does, with
/// the pack, file and line of the value the fault is about.
/// </summary>
/// <param name="defs">Every def of the pack set, bound, in load order.</param>
/// <param name="faults">Where the stage reports what it finds. A stage that adds nothing found nothing.</param>
public delegate void ContentCheck(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults);
