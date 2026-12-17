// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A tunable as the world being built holds it: what <see cref="ModuleBuilder.AddTunable{T}"/> hands back,
/// which the module gives its systems so they read the value under a declared read of
/// <see cref="Tunables.Store"/>. The value changes only through a
/// <see cref="Tunables.CommandType"/> command, so what a system reads in a tick is what the commands of that
/// tick and the ticks before it left (design section 9).
/// </summary>
/// <typeparam name="T">
/// The type of the value: <see cref="long"/> for a count or a limit, <see cref="Fixed64"/> for a price, a
/// rate or a ratio.
/// </typeparam>
public sealed class Tunable<T>
    where T : unmanaged
{
    private readonly TunableSlot _slot;
    private readonly WorldTunables _tunables;

    internal Tunable(TunableSlot slot, WorldTunables tunables)
    {
        _slot = slot;
        _tunables = tunables;
    }

    /// <summary>The tunable's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id => _slot.Id;

    /// <summary>The lowest value a set may give it.</summary>
    public T Minimum => Unsafe.BitCast<long, T>(_slot.Minimum);

    /// <summary>The highest value a set may give it.</summary>
    public T Maximum => Unsafe.BitCast<long, T>(_slot.Maximum);

    /// <summary>
    /// What it is set to until a command sets it: the def of the loaded content that names this tunable,
    /// or what the module named in its own code where no pack gives it one (goal.md, T5).
    /// </summary>
    public T Default => Unsafe.BitCast<long, T>(_slot.Default);

    /// <summary>
    /// What it is set to now. Inside a system's run, only a system that declared
    /// <see cref="Tunables.Store"/> among the stores it reads may ask; between two ticks a host may always
    /// look.
    /// </summary>
    /// <exception cref="StoreAccessException">
    /// The world checks store access and the system now running did not declare that it reads
    /// <see cref="Tunables.Store"/>.
    /// </exception>
    public T Value => Unsafe.BitCast<long, T>(_tunables.ValueAt(_slot.Row));
}
