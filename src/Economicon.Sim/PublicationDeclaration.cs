// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A publication as its module declares it: its stable ID, the store columns it copies at every tick
/// boundary, and the stores it reads (design section 4.2). A view subscribes to the ID and is handed the
/// copy; nothing about the reader's own rows is declared here, so one publication serves whichever view
/// subscribes.
/// </summary>
public sealed class PublicationDeclaration
{
    private readonly PublishedColumn[] _columns;

    /// <summary>Declares one publication of a module.</summary>
    /// <param name="id">The publication's stable identity, <c>pack:name</c>. Two may not share one.</param>
    /// <param name="columns">
    /// The columns it copies, numbered from 0 in this order. That number is the one the subscriber's
    /// <see cref="IPublicationWriter{T}"/> is told, so a reader's row is filled from the columns in the
    /// order they are named here.
    /// </param>
    public PublicationDeclaration(NamespacedId id, params ReadOnlySpan<PublishedColumn> columns)
    {
        Id = id;
        _columns = columns.ToArray();
    }

    /// <summary>The publication's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>The columns it copies, numbered from 0 in the order they were declared.</summary>
    public ReadOnlySpan<PublishedColumn> Columns => _columns;

    /// <summary>
    /// The entity components it copies instead of table store columns: the set an entity has to have to be
    /// copied at all, and the value each of its rows carries from each of them, numbered from 0 in this
    /// order (design section 4.3's archetypes). Each row also carries its own entity
    /// (<see cref="IPublicationWriter{T}.Write(ReadOnlySpan{Economicon.Core.EntityId}, Span{T})"/>), the
    /// rows are in ascending entity order within each archetype, and the archetypes are in the one order
    /// the world visits its tables in. A publication copies store columns or components, never both, and a
    /// component of several values is refused: a column of one is no single span of values.
    /// </summary>
    public IReadOnlyList<NamespacedId> Components { get; init; } = [];

    /// <summary>
    /// Whether the publication also hands over each row's value from the tick before, beside its current
    /// one, so a frame between two ticks can blend between them: how a module opts a publication of things
    /// that move into interpolation (design section 4.2). A reader of a publication that opts in keeps room
    /// for both (<see cref="PublicationHandover{T}"/>); one that does not copies and hands over nothing of
    /// the tick before.
    /// </summary>
    public bool PreviousValues { get; init; }

    /// <summary>
    /// The IDs of the stores this publication reads, under the rule a system's
    /// <see cref="SystemDeclaration.Reads"/> follows: every one of them has to be a store some module
    /// registered, or the world fails to load, and a world that checks fails a publication that copies a
    /// column of a store it did not name here. A publication writes nothing, so there is no list of writes.
    /// </summary>
    public IReadOnlyList<NamespacedId> Reads { get; init; } = [];
}
