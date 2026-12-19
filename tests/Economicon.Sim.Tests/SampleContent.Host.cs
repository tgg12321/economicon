// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// The sample pack behind a host, which is the half of this helper that needs one: the rest of it loads
/// packs and is shared with the projects that build their worlds another way (see Economicon.Persistence.Tests).
/// </summary>
internal static partial class SampleContent
{
    /// <summary>
    /// A host whose worlds are handed both halves of one load: the defs the packs write and the rules their
    /// files carry, which a world of the same modules binds its stores to.
    /// </summary>
    internal static WorldHost HostOf(params string[] folders)
    {
        var load = Load(folders);
        return new WorldHost { Defs = DatabaseOf(load), Rules = load.Rules };
    }
}
