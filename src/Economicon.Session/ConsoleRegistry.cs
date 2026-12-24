// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// Everything that may be run against one run, in one list: the control API methods the host answers and the
/// console commands the modules of its world registered (work/m5-devtools-console/goal.md,
/// <i>One registry</i>). A console and a control client are both told about them out of this and both run
/// them through it, so neither can offer what the other does not, and nothing has to be declared twice to
/// reach both.
/// </summary>
public sealed class ConsoleRegistry
{
    /// <summary>What <see cref="IndexOf"/> answers where no entry carries the name it was given.</summary>
    public const int NoEntry = -1;

    private readonly string[] _names;
    private readonly ConsoleEntry[] _declarations;
    private readonly ControlMethod[] _code;

    /// <summary>
    /// The registry of a run: <paramref name="methods"/> are what a control client may ask this host, and
    /// the console commands of <paramref name="world"/> are what its modules registered.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A module of <paramref name="world"/> registered a console command named like one of
    /// <paramref name="methods"/>, which no run can offer: running that name would reach whichever of the two
    /// the registry happened to hold first.
    /// </exception>
    public ConsoleRegistry(IReadOnlyList<RunnableEntry> methods, World world)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(world);

        var entries = new RunnableEntry[methods.Count + world.ConsoleCommandCount];
        for (var i = 0; i < methods.Count; i++)
        {
            entries[i] = methods[i];
        }

        for (var i = 0; i < world.ConsoleCommandCount; i++)
        {
            entries[methods.Count + i] = world.GetConsoleCommand(i);
        }

        _names = new string[entries.Length];
        for (var i = 0; i < _names.Length; i++)
        {
            _names[i] = entries[i].Declares.Name;
        }

        // One ordinal order over both sides, so what a console lists and what a client is told never depends
        // on which side an entry came from (the visibility rule: no hash-table order in an answer). Sorted
        // also puts a name the two sides share next to itself, and leaves the entries a half-typed name
        // completes to next to each other, which is what NamesStartingWith answers as one range.
        Array.Sort(_names, entries, StringComparer.Ordinal);
        if (ANameTwoSidesHold(_names) is { } shared)
        {
            throw new ArgumentException(
                $"A module of the world registered the console command '{shared}', which the control API of "
                + "this host already answers. Rename the module's command.",
                nameof(world));
        }

        _declarations = new ConsoleEntry[entries.Length];
        _code = new ControlMethod[entries.Length];
        for (var i = 0; i < entries.Length; i++)
        {
            _declarations[i] = entries[i].Declares;
            _code[i] = entries[i].Runs;
        }
    }

    /// <summary>
    /// What may be run against the run, in ordinal name order: each with the name it is run by, what running
    /// it does and the arguments it takes.
    /// </summary>
    public IReadOnlyList<ConsoleEntry> Entries => _declarations;

    /// <summary>
    /// Which entry carries <paramref name="name"/>, or <see cref="NoEntry"/> where none does. The whole name
    /// must match: a half-typed one is what <see cref="NamesStartingWith"/> answers for.
    /// </summary>
    public int IndexOf(ReadOnlySpan<char> name)
    {
        var from = FirstNameFrom(name);
        return from < _names.Length && name.SequenceEqual(_names[from]) ? from : NoEntry;
    }

    /// <summary>
    /// What running the <paramref name="index"/>th entry does, over the run this registry was built for.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is no entry of this registry, <see cref="NoEntry"/> among them.
    /// </exception>
    public ControlMethod Runs(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _code.Length);
        return _code[index];
    }

    /// <summary>
    /// The entries of <see cref="Entries"/> whose name starts with <paramref name="prefix"/>, as one range of
    /// that list: what a console completes a half-typed name with, in the registry's own order. An empty
    /// prefix answers every entry.
    /// </summary>
    public Range NamesStartingWith(ReadOnlySpan<char> prefix)
    {
        var from = FirstNameFrom(prefix);
        var to = from;
        while (to < _names.Length && _names[to].AsSpan().StartsWith(prefix, StringComparison.Ordinal))
        {
            to++;
        }

        return from..to;
    }

    // Where a name that starts with this text would be: the first entry that is not ordered before it. The
    // names are sorted, so every name starting with it follows, one after another, until one does not.
    private int FirstNameFrom(ReadOnlySpan<char> text)
    {
        var low = 0;
        var high = _names.Length;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (_names[middle].AsSpan().CompareTo(text, StringComparison.Ordinal) < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    // The name the two sides share, or null where every entry has its own. The names are sorted, so two of
    // one name are next to each other.
    private static string? ANameTwoSidesHold(string[] names)
    {
        for (var i = 1; i < names.Length; i++)
        {
            if (string.Equals(names[i], names[i - 1], StringComparison.Ordinal))
            {
                return names[i];
            }
        }

        return null;
    }
}
