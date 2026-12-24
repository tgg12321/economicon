// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.DrivenHost;
using Economicon.Session;
using Economicon.Session.Tests;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

/// <summary>
/// A real client reaching a real serve of a windowed host: it connects to the address the run published and
/// asks for the tree, a click and the tree again over the one connection, while the host draws its frames and
/// runs what arrived between them. This is the whole path the goal is about, with nothing standing in for the
/// wire (work/m5-ui-control/goal.md, <i>Over the control API</i>).
/// </summary>
// The serve runs a real host, and SDL's state is process-wide: one App may exist at a time, so this fixture
// never runs beside another.
[NonParallelizable]
public sealed class ScreenServeTests
{
    /// <summary>What the first client asks: the tree, a click on the bound button, then the tree again.</summary>
    private static (string Method, string? Arguments)[] ReadsClicksAndReadsAgain =>
    [
        (ScreenControl.Tree, null),
        (ScreenControl.Click, $$"""{"widget":"{{CheckScreen.OrderButton}}"}"""),
        (ScreenControl.Tree, null),
    ];

    private string _folder = null!;

    [SetUp]
    public void MakeARunFolder() =>
        _folder = Path.Combine(Path.GetTempPath(), "econ-screen-serve-" + Path.GetRandomFileName());

    [TearDown]
    public void RemoveTheRunFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void AClientOverOneConnection_ReadsTheTree_ClicksAButtonAndSeesTheClickInTheNextRead()
    {
        using var run = new DrivenScreenRun();
        using var control = HostControl.AskedFor(
            _folder, folder => [.. run.TickMethods(folder), .. run.Methods], TextWriter.Null)!;
        var published = ConnectionFile.ReadFrom(_folder)!;

        using var client = new AClientDrivingTheScreen(published, ReadsClicksAndReadsAgain);
        ServeWhileTheClientAsks(run, control, client);

        var first = JsonDocument.Parse(TheResultIn(client.Answers[0])).RootElement;
        var clicked = JsonDocument.Parse(TheResultIn(client.Answers[1])).RootElement;
        var second = JsonDocument.Parse(TheResultIn(client.Answers[2])).RootElement;
        TestContext.Out.WriteLine(string.Join(Environment.NewLine, client.Answers));
        Assert.Multiple(() =>
        {
            Assert.That(client.Failure, Is.Null);
            Assert.That(first.GetProperty("total").GetInt32(), Is.EqualTo(8), "the widgets of the screen");
            Assert.That(clicked.GetProperty("refusal").GetString(), Is.EqualTo("none"), "the click");
            Assert.That(run.Screen.CommandsGiven, Is.EqualTo(1), "the clicks that gave the bound command");

            // Each input shows in the next frame's tree read over the same connection: a click leaves the
            // widget holding the keyboard, as a real click does, and the read after it says so.
            Assert.That(
                second.GetProperty("frame").GetInt64(),
                Is.GreaterThan(clicked.GetProperty("frame").GetInt64()),
                "the frame the read after the click was taken at");
            Assert.That(
                WidgetNamed(second, CheckScreen.OrderButton).GetProperty("focused").GetBoolean(),
                Is.True,
                "the button the click left holding the keyboard");
        });
    }

    [Test]
    public void AClientNamingAnArgumentTheMethodDoesNotTake_IsRefusedAndTheConnectionGoesOn()
    {
        using var run = new DrivenScreenRun();
        using var control = HostControl.AskedFor(
            _folder, folder => [.. run.TickMethods(folder), .. run.Methods], TextWriter.Null)!;
        var published = ConnectionFile.ReadFrom(_folder)!;

        using var client = new AClientDrivingTheScreen(
            published,
            [(ScreenControl.Click, """{"widget":"buy","wheel":2}"""), (ScreenControl.Tree, null)]);
        ServeWhileTheClientAsks(run, control, client);

        TestContext.Out.WriteLine(string.Join(Environment.NewLine, client.Answers));
        Assert.Multiple(() =>
        {
            Assert.That(client.Failure, Is.Null);
            Assert.That(
                JsonDocument.Parse(client.Answers[0]).RootElement.GetProperty("error").GetProperty("message")
                    .GetString(),
                Does.Contain("wheel").And.Contains("ui:click"));

            // The connection was not ended over it: the very next request on it is answered.
            Assert.That(
                JsonDocument.Parse(TheResultIn(client.Answers[1])).RootElement.GetProperty("total").GetInt32(),
                Is.EqualTo(8));
        });
    }

    // The host thread: it draws frames and runs whatever arrived between them, which is what a controlled run
    // does for as long as it is being driven.
    private static void ServeWhileTheClientAsks(
        DrivenScreenRun run, ControlServer control, AClientDrivingTheScreen client)
    {
        while (!client.Finished)
        {
            run.Ticks.Draw(DrivenScreenRun.Clear);
            control.RunWhatArrived();
        }

        client.Join();
    }

    private static string TheResultIn(string response) =>
        JsonDocument.Parse(response).RootElement.GetProperty("result").ToString();

    private static JsonElement WidgetNamed(JsonElement tree, string id) =>
        tree.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal));

    /// <summary>
    /// A client on a thread of its own, as every client of a serve is: it connects to the published address
    /// and asks its requests in order over the one connection, keeping whatever came back.
    /// </summary>
    private sealed class AClientDrivingTheScreen : IDisposable
    {
        private readonly ConnectionFile _published;
        private readonly Thread _thread;
        private volatile bool _finished;

        internal AClientDrivingTheScreen(
            ConnectionFile published, IReadOnlyList<(string Method, string? Arguments)> asking)
        {
            _published = published;
            Asking = asking;
            _thread = new Thread(Ask) { IsBackground = true, Name = "a client driving a screen" };
            _thread.Start();
        }

        /// <summary>What this client asks, in order, over the one connection it opens.</summary>
        internal IReadOnlyList<(string Method, string? Arguments)> Asking { get; }

        /// <summary>The whole response to each of them, in that order.</summary>
        internal List<string> Answers { get; } = [];

        /// <summary>What went wrong on the client's own thread, or null where nothing did.</summary>
        internal string? Failure { get; private set; }

        internal bool Finished => _finished;

        internal void Join() => _thread.Join();

        public void Dispose()
        {
            _finished = true;
            _ = _thread.Join(TimeSpan.FromSeconds(10));
        }

        private void Ask()
        {
            try
            {
                using var connection = ControlClients.ConnectTo(_published.Endpoint);
                var id = 1;
                foreach (var (method, arguments) in Asking)
                {
                    Answers.Add(connection.Asks(_published.Token, method, arguments, id++));
                }
            }
            catch (Exception lost)
            {
                Failure = lost.ToString();
            }
            finally
            {
                _finished = true;
            }
        }
    }
}
