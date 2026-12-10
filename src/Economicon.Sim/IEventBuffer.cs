// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One world's buffer of one sim event type, whatever the payload. What <see cref="WorldEvents"/> needs of
/// every type it holds: which module owns it, how many events the tick has published and the clearing that
/// closes a tick.
/// </summary>
internal interface IEventBuffer
{
    /// <summary>The event type's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>The first module that named the type, which a type no module registered is reported with.</summary>
    public NamespacedId AskedBy { get; }

    /// <summary>The module that registered the type; none until one has.</summary>
    public NamespacedId RegisteredBy { get; set; }

    /// <summary>How many events of the type this tick has published.</summary>
    public int PublishedCount { get; }

    /// <summary>
    /// The tick is over: the sim reads none of this tick's events again. The payloads stay where they are,
    /// so nothing is copied and no array is taken.
    /// </summary>
    public void ClearForTheNextTick();

    /// <summary>
    /// The tick threw: its events are of a tick that did not happen, so they go without being handed to the
    /// host, which goes on reading the last tick that ran to its end.
    /// </summary>
    public void DropTheFailedTicksEvents();
}
