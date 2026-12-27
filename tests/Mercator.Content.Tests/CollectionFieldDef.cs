// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Content.Tests;

internal sealed record CollectionFieldDef<T>
{
    public required T Items { get; init; }
}
