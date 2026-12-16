// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// What a load gives its caller beside the world it restored (<see cref="SaveReader.Load"/>): what the save
/// said about itself, and the session that was playing it, which a host joining the game back up needs and
/// the load has already read.
/// </summary>
public sealed class LoadedSave
{
    internal LoadedSave(SaveMetadata metadata, SaveSession? session)
    {
        Metadata = metadata;
        Session = session;
    }

    /// <summary>What the save says about itself, as a browser would have listed it.</summary>
    public SaveMetadata Metadata { get; }

    /// <summary>The session that was playing the world, where the save holds one.</summary>
    public SaveSession? Session { get; }
}
