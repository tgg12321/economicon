// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An entity component whose values are <typeparamref name="T"/>: what a module gets back when it registers
/// one, and what its systems read and write the values through.
/// </summary>
public sealed class Component<T> : Component
    where T : unmanaged
{
    internal Component(NamespacedId id, NamespacedId module)
        : base(id, module)
    {
    }
}
