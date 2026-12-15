// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// What a control client can ask a served world to do. Every method here runs on the host thread between
/// ticks, with nothing else touching the world, and answers with where the world now is.
/// </summary>
internal sealed partial class ServedWorld
{
    private (string Name, ControlMethod Method)[] TheMethodsOverTheRun() =>
    [
        (ServedMethods.Stop.Name, Stop),
        (ServedMethods.StateHash.Name, StateHash),
        (ServedMethods.Step.Name, Step),
        (ServedMethods.Tick.Name, Tick),
    ];

    private void Tick(in ControlRequest _, Utf8JsonWriter result) => WriteWhereTheWorldIs(result);

    // How an agent checks that two runs of the same requests left the same world (visibility rule): the hash
    // of the state as it stands, not of the tick the run last closed, so it answers for a world between ticks.
    private void StateHash(in ControlRequest _, Utf8JsonWriter result)
    {
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        ReportJson.Hash(result, "stateHash", _run.World.StateHashNow());
        result.WriteEndObject();
    }

    private void Step(in ControlRequest _, Utf8JsonWriter result)
    {
        if (!_run.AdvanceTick())
        {
            var failed = _run.Errors[^1];
            throw new InvalidOperationException(FormattableString.Invariant(
                $"the world stopped at tick {failed.Tick}, in system '{failed.System}' of module '{failed.Module}': {failed.Message}"));
        }

        WriteWhereTheWorldIs(result);
    }

    private void Stop(in ControlRequest _, Utf8JsonWriter result)
    {
        // Read by the host thread itself, which has answered this request before it looks: the client gets
        // the tick the world stopped at, and nothing is served after that.
        _stopping = true;
        WriteWhereTheWorldIs(result);
    }

    private void WriteWhereTheWorldIs(Utf8JsonWriter result)
    {
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteEndObject();
    }
}
