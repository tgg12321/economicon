// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.HotReload;

/// <summary>How one attempt at preparing a reload candidate ended.</summary>
public enum ReloadAttemptResult
{
    /// <summary>The content loaded and checked clean: the attempt carries a candidate ready to apply.</summary>
    Prepared = 0,

    /// <summary>The content is broken: the attempt carries the loader's faults and no candidate.</summary>
    Failed = 1,

    /// <summary>
    /// A newer edit arrived while this attempt was loading, so whatever it read is already out of date and
    /// is thrown away rather than applied. The newer edit's own attempt follows.
    /// </summary>
    Superseded = 2,

    /// <summary>
    /// The content loaded clean but this world will not move to it: the attempt carries the reasons and no
    /// candidate (<see cref="Economicon.Sim.ReloadLimits"/>).
    /// </summary>
    Refused = 3,
}
