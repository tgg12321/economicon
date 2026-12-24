// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Cli.Tests;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// The one set of steps every host serving the UI methods is held to, here against a windowed game host
/// drawing real frames. The same steps run against <c>econ serve</c> in <c>ServedScreenTests</c>, and the
/// assertions live with the steps, so an answer that differs between the two fails on the side that differs
/// (work/m5-ui-control/goal.md, <i>Over the control API</i>).
/// </summary>
// A real host, and SDL's state is process-wide: one App may exist at a time, so this fixture never runs
// beside another.
[NonParallelizable]
public sealed class ScreenMethodsOverAHostTests
{
    [Test]
    public void TheUiMethods_FromAWindowedHost_AnswerTheShapesEveryHostAnswers()
    {
        using var run = new DrivenScreenRun();

        ScreenMethodsByWidgetId.AnswerTheSameShapes(
            (method, arguments) => Answered(run, method, arguments),
            new ScreenMethodsByWidgetId.ScreenWidgets(
                CheckScreen.OrderButton,
                CheckScreen.LockedButton,
                CheckScreen.Page,
                CheckScreen.Field,
                CheckScreen.Table));
    }

    // The method's own result, as the server would write it into a client's answer.
    private static string Answered(DrivenScreenRun run, string name, string? arguments)
    {
        var method = run.Methods
            .Single(method => string.Equals(method.Name, name, StringComparison.Ordinal)).Method;
        var request = new ControlRequest(
            name,
            default,
            string.IsNullOrEmpty(arguments) ? default : Encoding.UTF8.GetBytes(arguments));
        var written = new ArrayBufferWriter<byte>();
        using (var result = new Utf8JsonWriter(written))
        {
            method(request, result);
        }

        return Encoding.UTF8.GetString(written.WrittenSpan);
    }
}
