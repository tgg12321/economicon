// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// One piece of a tick's work (design section 4.4). A system holds no state that belongs to the world: it is
/// handed what it needs when its module creates it, and the tick it is running in through its
/// <see cref="SystemContext"/>.
/// </summary>
public interface ISystem
{
    /// <summary>Does this system's work for one tick.</summary>
    public void Run(in SystemContext context);
}
