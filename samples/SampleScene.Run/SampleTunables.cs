// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;

namespace SampleScene.Run;

/// <summary>
/// The tunables of a run of the sample as its development tools list and change them: the listing the panel
/// shows, read off the world the run built, and the one command a set from the panel gives. This is what a
/// game's own program writes to have a working tunables panel, and nothing of it is in the engine.
/// </summary>
/// <remarks>
/// The world is read once, on the thread that built it and before the thread that advances it exists, so
/// nothing here reaches a running world: the frame thread may not (.claude/rules/performance.md). The numbers
/// are the whole numbers the values are stored as, which is the form the control API gives them in and
/// <c>world:set-tunable</c> takes one in, so a number read off the panel can be typed back anywhere.
/// </remarks>
internal sealed class SampleTunables
{
    /// <summary>
    /// The action a set from the panel gives, mapped to the engine's set-tunable command type. One action
    /// carries every set: the value it submits is the one the panel last took, written into the payload as
    /// the command is submitted, so a set allocates nothing a frame would have to collect.
    /// </summary>
    internal const string SetFromThePanel = "sample:set-a-tunable";

    /// <summary>What the panel lists for a world that registered no tunable at all.</summary>
    internal const string NoneRegistered = "this run's world registers no tunable.";

    /// <summary>What the panel lists before the run has built its world.</summary>
    private const string NotReadYet = "this run has not built its world yet.";

    // Held per run rather than statically: a presentation assembly keeps no static state of its own
    // (tests/Economicon.Quality.Tests/PresentationArchitectureTests).
    private readonly NamespacedId _set = new(SetFromThePanel);

    private TunableSetting[] _settings = [];
    private string _listing = NotReadYet;
    private ActionCommands? _commands;
    private SetTunable _next;

    /// <summary>Every tunable of the run with its type, range and value, one to a line, as the panel shows it.</summary>
    internal string Listing => _listing;

    /// <summary>
    /// Reads every tunable <paramref name="world"/>'s modules registered, which is what the panel lists.
    /// Called where the world is built and never once it is running.
    /// </summary>
    internal void ReadFrom(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _settings = new TunableSetting[world.TunableCount];
        for (var at = 0; at < _settings.Length; at++)
        {
            _settings[at] = world.GetTunable(at);
        }

        _listing = ListedAgain();
    }

    /// <summary>
    /// Maps the one action a set gives onto the engine's set-tunable command type in
    /// <paramref name="commands"/>, which the host hands out once its simulation has started. A change
    /// before this is refused with a reason rather than dropped.
    /// </summary>
    internal void TakeChangesFrom(ActionCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands;
        commands.Add(
            _set,
            new NamespacedId(Tunables.CommandType),
            payload => SetTunable.Write(payload, in _next));
    }

    /// <summary>
    /// Submits one set from the panel, as the change delegate a game's program hands the tools: the tunable
    /// is looked up in what the world registered, the value is held to the range it was registered with, and
    /// what goes to the simulation is a command.
    /// </summary>
    internal int Change(ReadOnlySpan<char> tunable, ReadOnlySpan<char> value, Span<char> answer)
    {
        var row = RowOf(tunable);
        if (row < 0)
        {
            return Written($"this run has no tunable called '{tunable}'.", answer);
        }

        var setting = _settings[row];
        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var asked))
        {
            return Written($"'{value}' is not one of the whole numbers this panel sets.", answer);
        }

        if (asked < setting.Minimum || asked > setting.Maximum)
        {
            return Written(
                $"{setting.Id} takes {setting.Minimum} to {setting.Maximum}, and {asked} is outside that.",
                answer);
        }

        if (_commands is not { } commands)
        {
            return Written($"{setting.Id} cannot be set yet: this run has not started its simulation.", answer);
        }

        _next = new SetTunable(setting.Id.Key, setting.Type, asked);
        commands.Submit(_set);

        // The panel lists what the run was last told to set, not what the world holds this instant: the
        // frame thread may not read a world another thread is advancing, and the value every tick from the
        // next one on reads is the one just submitted.
        _settings[row] = setting with { Value = asked };
        _listing = ListedAgain();
        return Written($"{setting.Id} will be {asked} from the next tick.", answer);
    }

    // Which of the world's tunables the panel named, or -1 for one it holds none of. The IDs are the strings
    // the world was built with, so matching one costs a comparison and no text.
    private int RowOf(ReadOnlySpan<char> tunable)
    {
        for (var at = 0; at < _settings.Length; at++)
        {
            if (tunable.SequenceEqual(_settings[at].Id.ToString()))
            {
                return at;
            }
        }

        return -1;
    }

    private string ListedAgain()
    {
        if (_settings.Length == 0)
        {
            return NoneRegistered;
        }

        var lines = new string[_settings.Length];
        for (var at = 0; at < lines.Length; at++)
        {
            lines[at] = Listed(_settings[at]);
        }

        return string.Join('\n', lines);
    }

    // One tunable as the panel shows it, in the words and the numbers the control API's own listing uses
    // (econ call world:tunables), so the two never disagree about what a run holds.
    private static string Listed(in TunableSetting setting)
    {
        var kind = setting.Type == TunableValueType.Fixed ? "rate" : "whole";
        return FormattableString.Invariant(
            $"{setting.Id} {kind} {setting.Minimum} to {setting.Maximum} = {setting.Value}");
    }

    // One answer written where the tools asked for it, cut to the room they gave. A change is submitted at a
    // click, so a string built here is one a developer's click paid for and no frame does.
    private static int Written(ReadOnlySpan<char> shown, Span<char> answer)
    {
        var written = shown[..Math.Min(shown.Length, answer.Length)];
        written.CopyTo(answer);
        return written.Length;
    }
}
