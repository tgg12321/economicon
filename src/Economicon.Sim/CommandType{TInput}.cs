// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A command type that runs one action. The payload is read through the engine's byte format, which bounds
/// every read by the bytes it was given; bytes the format refuses, or bytes left over after the input, are a
/// rejection rather than a failed tick, because a payload comes from a player, a peer or a save. So is an
/// entity the payload names that is not alive, for a type that names one.
/// </summary>
internal sealed class CommandType<[DynamicallyAccessedMembers(CommandPayloadLayout.Fields)] TInput> : CommandType
    where TInput : unmanaged
{
    private readonly WorldAction<TInput> _action;
    private readonly CommandPayloadReader<TInput> _read;

    // Where the entity the command acts on is in the input, for a type whose commands act on one; none for
    // a type whose commands act on no entity, which is the common case and costs one comparison.
    private readonly CommandEntityTarget<TInput>? _target;

    private readonly EntityIdAllocator _entities;
    private readonly ActionVerdict _unreadablePayload;
    private readonly ActionVerdict _noSuchEntity;

    internal CommandType(
        NamespacedId id,
        NamespacedId module,
        WorldAction<TInput> action,
        CommandPayloadReader<TInput> read,
        CommandEntityTarget<TInput>? target,
        RegisteredCommands registered)
        : base(id, module, ContentReferencesOf(id))
    {
        _action = action;
        _read = read;
        _target = target;
        _entities = registered.Entities;
        _unreadablePayload = ActionVerdict.RejectedBecause(registered.UnreadablePayload);
        _noSuchEntity = ActionVerdict.RejectedBecause(registered.NoSuchEntity);
    }

    internal override ActionVerdict Apply(in SystemContext context, ReadOnlySpan<byte> payload)
    {
        if (!TryRead(payload, out var input))
        {
            return _unreadablePayload;
        }

        // Before the action's own validation, and so before anything reaches the entity by its ID: an ID
        // whose entity is gone would otherwise find the row of whatever took its slot, and an action that
        // checked it itself would be every pack writing the engine's check again.
        return _target is not null && !_entities.IsAlive(_target(in input))
            ? _noSuchEntity
            : _action.Run(in context, in input);
    }

    internal override bool PayloadReads(ReadOnlySpan<byte> payload) => TryRead(payload, out _);

    // The one place a payload's bytes are turned into an input. The format refuses by throwing, which is
    // caught here and nowhere else: this is the boundary untrusted bytes cross, and past it an input is a
    // value of its type like any other.
    private bool TryRead(ReadOnlySpan<byte> payload, out TInput input)
    {
        try
        {
            var reader = new ByteReader(payload);
            input = _read(ref reader);

            // Bytes after the input are refused, not ignored: a payload has one byte form, so what a peer
            // sent and what the tick read are the same question on every machine.
            reader.ExpectEnd();
            return true;
        }
        catch (ByteFormatException)
        {
            input = default;
            return false;
        }
    }

    // Worked out here rather than where a module registers a type, because the engine's own content reload
    // and tunable commands build their type directly (WorldContent, WorldTunables) and a registration the
    // walk never saw would restore its references as the numbers a save held.
    private static int[] ContentReferencesOf(NamespacedId id) =>
        CommandPayloadLayout.WhyItsContentReferencesCannotBeFound(typeof(TInput), out var referencesAt) is
        { } refused
            ? throw new ArgumentException(
                $"Command type '{id}' cannot carry {typeof(TInput)}: {refused}.", nameof(id))
            : referencesAt;
}
