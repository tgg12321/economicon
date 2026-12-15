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
        ("host:stop", Stop),
        ("world:step", Step),
        ("world:tick", Tick),
    ];

    private void Tick(in ControlRequest _, Utf8JsonWriter result) => WriteWhereTheWorldIs(result);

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
