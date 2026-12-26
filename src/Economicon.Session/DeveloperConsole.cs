// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Session;

/// <summary>
/// One console session over one run: a typed line names an entry of the <see cref="ConsoleRegistry"/> and
/// gives it its arguments, and the answer is the JSON a control client gets for the same entry
/// (work/m5-devtools-console/goal.md, <i>One registry</i>). The lines the session has run are kept, and a
/// half-typed name is completed out of the registry, so a developer works the way a console works.
/// </summary>
/// <remarks>
/// A line is read where it lies: the buffers the arguments and the answer are built in belong to the session
/// and are written again for each line, so a console running a command every frame allocates nothing once it
/// is warm (goal.md, <i>Performance</i>). A line nobody can run - an unknown name, a missing or malformed
/// value, or a command that threw - leaves <see cref="RefusedBecause"/> saying what was wrong, and the
/// session goes on taking lines.
/// </remarks>
public sealed class DeveloperConsole : IDisposable
{
    /// <summary>
    /// The most characters one line holds. The same as the engine's own text field holds
    /// (<c>Economicon.UI.EditableText.MostCharactersAFieldHolds</c>), which is where a typed line comes from,
    /// so nothing a developer can type into the console is a line it then refuses for its length.
    /// </summary>
    public const int MostCharactersALineHolds = 256;

    /// <summary>
    /// How many lines a session keeps: the last sixty-four it ran, the refused ones among them. Past that
    /// the oldest is dropped. Sixty-four lines of <see cref="MostCharactersALineHolds"/> characters are 32 kB
    /// a session, allocated once (progress.md, T2).
    /// </summary>
    public const int LinesOfHistoryKept = 64;

    private readonly ConsoleRegistry _registry;
    private readonly Func<string?>? _whyNoCommandIsTaken;

    // The lines the session has run, oldest first, as a ring of buffers written again rather than strings
    // allocated per line. _lines is how many of them hold a line; _next is where the following one goes.
    private readonly char[][] _history = new char[LinesOfHistoryKept][];
    private readonly int[] _lengths = new int[LinesOfHistoryKept];
    private int _next;

    private readonly ArrayBufferWriter<byte> _arguments = new(MostCharactersALineHolds);
    private readonly Utf8JsonWriter _argumentsWritten;
    private readonly ArrayBufferWriter<byte> _answer = new(MostCharactersALineHolds);
    private readonly Utf8JsonWriter _answerWritten;

    /// <summary>
    /// A console over <paramref name="registry"/>: what it can run is what that lists.
    /// <paramref name="whyNoCommandIsTaken"/> is asked, for each line, why the run this console is over
    /// takes no command of its own - what a playback of a recording answers
    /// (<c>ReplayScrub.TakesNoCommand</c>) - and a line that would change the world is then refused with
    /// that reason instead of running. A console over a run that takes commands is handed none, or one that
    /// answers null, and runs every line it lists.
    /// </summary>
    public DeveloperConsole(ConsoleRegistry registry, Func<string?>? whyNoCommandIsTaken = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _whyNoCommandIsTaken = whyNoCommandIsTaken;
        _argumentsWritten = new Utf8JsonWriter(_arguments);
        _answerWritten = new Utf8JsonWriter(_answer);
        for (var i = 0; i < _history.Length; i++)
        {
            _history[i] = new char[MostCharactersALineHolds];
        }
    }

    /// <summary>
    /// What the last line answered, as the JSON a control response carries for the same entry. Empty where
    /// the last line was refused.
    /// </summary>
    public ReadOnlySpan<byte> Answer => _answer.WrittenSpan;

    /// <summary>
    /// Why the last line was refused, in one sentence naming what was wrong with it, or null where it ran.
    /// </summary>
    public string? RefusedBecause { get; private set; }

    /// <summary>How many of the lines the session ran are still kept, at most <see cref="LinesOfHistoryKept"/>.</summary>
    public int LinesRun { get; private set; }

    /// <summary>
    /// Runs one typed line: <c>&lt;name&gt; &lt;value&gt; ...</c>, the values in the order the entry's
    /// arguments are declared in, a value with spaces in double quotes. True where the entry ran, with
    /// <see cref="Answer"/> holding what it answered; false where the line was refused, with
    /// <see cref="RefusedBecause"/> saying why.
    /// </summary>
    public bool Run(ReadOnlySpan<char> line)
    {
        RefusedBecause = null;
        _answer.ResetWrittenCount();
        _answerWritten.Reset();
        if (line.Length > MostCharactersALineHolds)
        {
            return RefusedWith(FormattableString.Invariant(
                $"a console line holds at most {MostCharactersALineHolds} characters."));
        }

        var typed = line.Trim();
        if (typed.IsEmpty)
        {
            return RefusedWith("nothing was typed.");
        }

        Remember(typed);
        var firstSpace = typed.IndexOf(' ');
        var name = firstSpace < 0 ? typed : typed[..firstSpace];
        var values = firstSpace < 0 ? [] : typed[(firstSpace + 1)..];
        var index = _registry.IndexOf(name);
        if (index == ConsoleRegistry.NoEntry)
        {
            return RefusedWith($"this run has nothing named '{name}'. Its entries are listed by name.");
        }

        if (_registry.Entries[index].ChangesTheWorld && _whyNoCommandIsTaken?.Invoke() is { } why)
        {
            return RefusedWith($"'{_registry.Entries[index].Name}' would change the world. {why}");
        }

        return TheValuesGiven(_registry.Entries[index], values)
            && TheEntryRan(_registry.Entries[index].Name, _registry.Runs(index));
    }

    /// <summary>
    /// The <paramref name="index"/>th line the session has run, 0 being the oldest it still keeps.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="LinesRun"/>.
    /// </exception>
    public ReadOnlySpan<char> LineRun(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, LinesRun);
        var kept = (_next - LinesRun + index + _history.Length) % _history.Length;
        return _history[kept].AsSpan(0, _lengths[kept]);
    }

    /// <summary>
    /// The entries of the registry whose name starts with <paramref name="prefix"/>, as one range of
    /// <see cref="ConsoleRegistry.Entries"/>: what a half-typed name completes to.
    /// </summary>
    public Range NamesStartingWith(ReadOnlySpan<char> prefix) => _registry.NamesStartingWith(prefix);

    // The request's params, written out of the values the line carries against what the entry declares it
    // takes. A value that is not what its argument takes, one the line leaves out that the entry needs, or
    // one more than it takes, refuses the line naming the argument and what it is for.
    private bool TheValuesGiven(ConsoleEntry entry, ReadOnlySpan<char> values)
    {
        _arguments.ResetWrittenCount();
        _argumentsWritten.Reset();
        _argumentsWritten.WriteStartObject();
        var left = values;

        // By index, not foreach: the declarations are an IReadOnlyList, whose enumerator a foreach allocates,
        // and this runs on the frame path (DeveloperConsoleAllocationTests).
        for (var i = 0; i < entry.Takes.Count; i++)
        {
            var argument = entry.Takes[i];
            switch (NextValueIn(ref left, out var value))
            {
                case ValueRead.None when argument.Optional:
                    continue;
                case ValueRead.None:
                    return RefusedWith(
                        $"'{entry.Name}' was given no '{argument.Name}'. {argument.Means}");
                case ValueRead.UnclosedQuote:
                    return RefusedWith(
                        $"the value of '{argument.Name}' opens a quote that the line never closes.");
                default:
                    if (!TheValueWritten(argument, value))
                    {
                        return false;
                    }

                    break;
            }
        }

        switch (NextValueIn(ref left, out var tooMany))
        {
            case ValueRead.UnclosedQuote:
                return RefusedWith($"'{entry.Name}' is given a quote that the line never closes.");
            case ValueRead.Read:
                return RefusedWith(FormattableString.Invariant(
                    $"'{entry.Name}' takes {entry.Takes.Count} values; '{tooMany.ToString()}' is one too many."));
            default:
                break;
        }

        _argumentsWritten.WriteEndObject();
        _argumentsWritten.Flush();
        return true;
    }

    private bool TheValueWritten(ConsoleArgument argument, ReadOnlySpan<char> value)
    {
        if (argument.Kind == ConsoleArgumentKind.Text)
        {
            _argumentsWritten.WriteString(argument.Name, value);
            return true;
        }

        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
        {
            return RefusedWith(
                $"the '{argument.Name}' of this line is '{value}', which is no whole number. {argument.Means}");
        }

        _argumentsWritten.WriteNumber(argument.Name, number);
        return true;
    }

    // Running an entry is running whatever a mod or the engine put behind it, so anything it throws is
    // answered rather than ending the session, exactly as a control client is answered (ControlConnection).
    private bool TheEntryRan(string name, ControlMethod runs)
    {
        try
        {
            runs(new ControlRequest(name, default, _arguments.WrittenMemory), _answerWritten);
            _answerWritten.Flush();
            return true;
        }
        catch (Exception failed)
        {
            _answer.ResetWrittenCount();
            _answerWritten.Reset();
            return RefusedWith(failed.Message);
        }
    }

    /// <summary>Lets go of the writers the session built its answers with.</summary>
    public void Dispose()
    {
        _argumentsWritten.Dispose();
        _answerWritten.Dispose();
    }

    private bool RefusedWith(string reason)
    {
        RefusedBecause = reason;
        return false;
    }

    // Keeps the line as one the session ran, dropping the oldest once the history is full.
    private void Remember(ReadOnlySpan<char> line)
    {
        line.CopyTo(_history[_next]);
        _lengths[_next] = line.Length;
        _next = (_next + 1) % _history.Length;
        LinesRun = LinesRun < _history.Length ? LinesRun + 1 : _history.Length;
    }

    // The next value of the line, which is what stands until the next space, or what a pair of double quotes
    // holds where one opens it. The line is left after that value.
    private static ValueRead NextValueIn(ref ReadOnlySpan<char> line, out ReadOnlySpan<char> value)
    {
        value = [];
        var from = line;
        while (!from.IsEmpty && from[0] == ' ')
        {
            from = from[1..];
        }

        if (from.IsEmpty)
        {
            line = from;
            return ValueRead.None;
        }

        if (from[0] == '"')
        {
            var closing = from[1..].IndexOf('"');
            if (closing < 0)
            {
                line = [];
                return ValueRead.UnclosedQuote;
            }

            value = from[1..(closing + 1)];
            line = from[(closing + 2)..];
            return ValueRead.Read;
        }

        var space = from.IndexOf(' ');
        value = space < 0 ? from : from[..space];
        line = space < 0 ? [] : from[(space + 1)..];
        return ValueRead.Read;
    }

    private enum ValueRead
    {
        None,
        Read,
        UnclosedQuote,
    }
}
