// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The scope of the entity a log's lines carry: <c>using var _ = log.ForEntity(cart);</c>. Disposing it puts
/// back the entity of the scope around it, so a line written after an inner scope is still about the entity
/// the caller was working on. A ref struct, so a system cannot keep one past its own run.
/// </summary>
public readonly ref struct LoggedEntity
{
    private readonly JsonLinesLog _log;
    private readonly EntityId _outer;

    internal LoggedEntity(JsonLinesLog log, EntityId entity)
    {
        _log = log;
        _outer = log.Entity;
        log.Entity = entity;
    }

    public void Dispose() => _log.Entity = _outer;
}
