// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>Identity of the engine build. Placeholder until the first real subsystem lands.</summary>
public static class EngineInfo
{
    public const string Name = "Economicon";

    /// <summary>Version of the data contract the engine exposes to games (bumped on breaking changes).</summary>
    public const int ContractVersion = 0;

    /// <summary>
    /// Which results this engine gives: the version a recorded run is played back on. A replay records it and
    /// is refused before its first tick on a build whose number differs (design section 6, "a replay is valid
    /// only on the engine version that recorded it").
    /// </summary>
    /// <remarks>
    /// Raised by hand, and only when a change can make the same seed, content and commands give a different
    /// hash: a system's arithmetic, the tick order, a store's bytes, the hash itself. It is not raised for a
    /// change that cannot move a hash, so a committed replay goes stale only when it would truly no longer
    /// play back. Nothing in the build stamps it, so the JIT and NativeAOT builds of one commit record the
    /// same number (work/m2-replays/progress.md, T2). Forgetting to raise it costs no correctness: such a
    /// replay plays and its checkpoint hashes differ, which names the first tick that moved.
    /// </remarks>
    public const int SimulationVersion = 1;
}
