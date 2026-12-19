// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The names a load opens its profiler zones under, one for each stage of
/// <see cref="SaveLoad"/> (design section 6): a host that switches its world's profiler on before a load
/// reads back what each stage of that load cost, under these names, and nothing else has to be timed by hand.
/// A stage may be recorded more than once in one load - the checking is done where each thing to check is
/// read - so a reader sums the records a name has.
/// </summary>
/// <remarks>
/// A load reads no clock of its own: the profiler the world was built with holds the host's time source, and
/// a load into a world whose profiler is not capturing records nothing and costs one check a stage.
/// </remarks>
public static class SaveZones
{
    /// <summary>Reading the save's bytes off the stream it is read from.</summary>
    public const string Read = "save:read";

    /// <summary>Decompressing the world the save's chunks carry.</summary>
    public const string Decompress = "save:decompress";

    /// <summary>
    /// Checking the save: its head against the limits, its chunks' hashes, the head and the world it carries
    /// against each other, and the saved world against the world it is going into - pairing the save's stores
    /// with that world's own and running what has to be migrated.
    /// </summary>
    public const string Check = "save:check";

    /// <summary>
    /// Putting the saved world's content references on this run's dense content IDs, which a save whose packs
    /// number the content otherwise needs before any of it is restored.
    /// </summary>
    public const string Remap = "save:remap";

    /// <summary>Putting the world back from what was read and checked.</summary>
    public const string Restore = "save:restore";
}
