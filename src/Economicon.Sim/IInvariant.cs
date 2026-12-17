// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// A rule a world must always keep, declared by the module that knows it and checked by the engine itself
/// every N ticks (design section 9). An invariant only reads the world and reports what it finds broken; it
/// never changes anything, so a run that checks gets the same result as one that does not.
/// </summary>
public interface IInvariant
{
    /// <summary>
    /// Checks the rule for the tick <paramref name="context"/> names. An invariant reaches the state it reads
    /// through what its module handed it when it was created.
    /// </summary>
    public void Check(in InvariantContext context);
}
