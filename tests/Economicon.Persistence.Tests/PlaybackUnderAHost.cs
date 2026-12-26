// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A game host whose simulation is a playback of a recording, wired the way a game's own program wires one:
/// every delegate of the host's session port is a member of the scrub, and the tools' own time controls drive
/// it (work/m5-replay-scrubber/plan.json, T3).
/// </summary>
/// <remarks>
/// The host runs on the wall clock, as a game does, so a test that lets the playback run gets the rate the
/// speed it chose means. Everything a control is asked for is read back on this thread, between frames, which
/// is where the tools read it.
/// </remarks>
internal sealed class PlaybackUnderAHost : IDisposable
{
    /// <summary>The page a state query of these tests is answered in: every row of a small store.</summary>
    internal static readonly StatePage WholeStore = StateLimits.Of(defaultPageSize: 64, largestPageSize: 256)
        .FirstPage;

    // How long a control or an answer is given before the test says the host never answered it. Generous: it
    // is a deadline against a hang on a PC other agents are working on, not a budget.
    private const long SecondsAnAnswerIsGiven = 60;

    // The host's own numbers: one order in flight at a time, a payload as large as these worlds' commands,
    // and the smallest window its renderer will make.
    private const int OrderCapacity = 4;
    private const int PayloadBytes = SnapshotHost.CommandPayloadByteLimit;
    private const int WindowSide = 8;
    private const int RenderPasses = 2;
    private const int RenderTargets = 1;

    // Nothing here reads a sample; the samplers exist because a playback's world registers its series.
    private const int SamplesKept = 8;

    private readonly List<MetricSampler> _samplers = [];
    private readonly SnapshotHost _services = new();
    private readonly JsonLinesLog _log = new(Stream.Null, world: 0, LogLevel.Information);
    private readonly Func<NamespacedId, IModule?> _modules;

    /// <summary>
    /// A host playing <paramref name="recording"/>, or one with nothing open yet where it is null: a test
    /// that opens a recording from the tools' own panel starts the host before there is one
    /// (work/m5-replay-scrubber/plan.json, T4).
    /// </summary>
    internal PlaybackUnderAHost(Replay? recording, Func<NamespacedId, IModule?> modules)
    {
        _modules = modules;
        Scrub = new ReplayScrub(TheRunOf);
        if (recording is not null)
        {
            Scrub.Open(recording);
            Scrub.WaitUntilItStands();
        }

        Host = new GameHost(
            _log,
            new RendererSettings(RenderPasses, RenderTargets, RendererSettings.DefaultUploadBytesPerFrame),
            WindowSide,
            WindowSide);
        Host.StartSimulation(
            workers: 1,
            OrderCapacity,
            PayloadBytes,
            _ => new SessionPort(
                Scrub.TryPlayTheNextTick,
                (_, type, _) => Scrub.RefuseACommand(type),
                () => Scrub.NextTick,
                Scrub.StateHashNow,
                takeEvents: null,
                Scrub.WriteTheState));
        Controls = new TimeControls(Host);
        WhatAFrameReads = () => _ = Controls.ReadWhatTheRunAnswered();
    }

    internal ReplayScrub Scrub { get; }

    internal GameHost Host { get; }

    internal TimeControls Controls { get; }

    /// <summary>
    /// What one frame reads of whatever the run answered a control. A screen open over this host reads that
    /// in its own refresh (<see cref="DevTools.ToolsScreen.Refresh"/>) and a control's answer is taken once,
    /// so a fixture that opens one puts its frame here instead.
    /// </summary>
    internal Action WhatAFrameReads { get; set; }

    /// <summary>A frame as a game runs one, with the tools taking whatever the run answered a control.</summary>
    internal void Frame()
    {
        WhatAFrameReads();
        _ = Host.NextFrame(default);
    }

    /// <summary>Holds the playback where it stands, and reads the tick the host answered at.</summary>
    internal void Hold()
    {
        Assert.That(Controls.Pause(), Is.True, "the run was asked to hold");
        FramesUntilTheControlAnswers();
    }

    /// <summary>Lets the playback run on at the speed the controls hold.</summary>
    internal void GoOn()
    {
        Assert.That(Controls.Resume(), Is.True, "the run was asked to go on");
        FramesUntilTheControlAnswers();
    }

    /// <summary>Changes the speed a running playback goes on at.</summary>
    internal void ChangeSpeedTo(int speed)
    {
        Assert.That(Controls.ChangeSpeedTo(speed), Is.True, "the run was asked for that speed");
        FramesUntilTheControlAnswers();
    }

    /// <summary>Asks a held playback for exactly one more tick of the recording.</summary>
    internal void StepOneTick()
    {
        Assert.That(Controls.StepOneTick(), Is.True, "the run was asked for one tick");
        FramesUntilTheControlAnswers();
    }

    /// <summary>Lets the playback run until it stands at <paramref name="tick"/> of the recording, or fails.</summary>
    internal void FramesUntilItHasPlayed(long tick)
    {
        FramesUntil(() => Scrub.Tick >= tick, $"the playback reached tick {tick}");
    }

    /// <summary>
    /// Jumps the playback to <paramref name="tick"/> and waits for it, for a test that reads the world there
    /// rather than the progress of getting to it.
    /// </summary>
    internal void JumpTo(long tick)
    {
        Scrub.JumpTo(tick);
        Scrub.WaitUntilItStands();
    }

    /// <summary>
    /// Runs frames until the playback has refused <paramref name="commands"/> commands in all. The count is
    /// the test's own and not one read here: the host's thread may refuse a command before this is called.
    /// </summary>
    internal void FramesUntilItHasRefused(int commands)
    {
        FramesUntil(() => Scrub.CommandsRefused >= commands, "the playback refused the command");
    }

    /// <summary>The boundary the host hashed its state at, and the hash of the world it holds there.</summary>
    internal (long Tick, ulong Hash) StateHash()
    {
        Host.QueueStateHash();
        long tick = 0;
        var hash = 0ul;
        FramesUntil(() => Host.TryReadStateHash(out tick, out hash), "the host answered the state hash");
        return (tick, hash);
    }

    /// <summary>The boundary the host answered <paramref name="query"/> at, and the answer as its text.</summary>
    internal (long Tick, string Answer) StateAnswer(StateQuery query)
    {
        Host.QueueStateQuery(query, WholeStore);
        long tick = 0;
        var answer = "";
        FramesUntil(
            () =>
            {
                if (!Host.TryReadStateQuery(out tick, out var bytes))
                {
                    return false;
                }

                answer = Encoding.UTF8.GetString(bytes);
                return true;
            },
            $"the host answered the query '{query}'");
        return (tick, answer);
    }

    public void Dispose()
    {
        Host.Dispose();
        Scrub.Dispose();
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }

        _services.Dispose();
        _log.Dispose();
    }

    internal void FramesUntilTheControlAnswers()
    {
        FramesUntil(() => !Controls.Waiting, "the run answered the control");
    }

    private void FramesUntil(Func<bool> answered, string what)
    {
        var giveUpAt = Stopwatch.GetTimestamp() + (Stopwatch.Frequency * SecondsAnAnswerIsGiven);
        while (Stopwatch.GetTimestamp() < giveUpAt)
        {
            Frame();
            if (answered())
            {
                return;
            }
        }

        Assert.Fail($"{what} within the time allowed");
    }

    // Every playback the scrub builds gets a metric sampler of its own, because a world registers its series
    // into the sampler it is given and a sampler takes the series of one world alone. They are made on the
    // scrub's own thread and disposed here once it has been joined.
    private ReplayedRun TheRunOf(Replay recording)
    {
        var metrics = new MetricSampler(SamplesKept);
        _samplers.Add(metrics);
        return ReplayedRun.Of(recording, _modules, RecordedRuns.HostOf(_services) with { Metrics = metrics });
    }
}
