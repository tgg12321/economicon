// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Economicon.Audio;
using Economicon.Content;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>
/// <c>econ audio</c>: loads a pack set's buses and sounds through the API a game uses, starts the sounds the
/// command line named and says what is playing, on which bus, at what volume, and what was refused. This is
/// how an agent hears a run by reading, with no window, no device and nobody listening
/// (.claude/rules/visibility.md, goal.md *Agents can hear by reading*).
/// </summary>
internal static class AudioCommand
{
    /// <summary>
    /// How many sounds the mixer plays at once when the command line names no number: the count the goal's
    /// frame budget is measured at, so what an agent reads here is the mixer a game really ships.
    /// </summary>
    public const int DefaultVoices = 64;

    // 512 frames is about 10 ms at the mixer's rate: the order of block a device asks for at a time, so a
    // run that renders here asks for the mix the way a game's device would.
    private const int RenderBlockFrames = 512;

    // The frame a game on this engine is held to, which is the pace a host pumps its sound device at.
    private const float AFrameAt144Fps = 1f / 144f;

    // A real device takes its samples in real time, so waiting for it to play a long --render would hang a
    // run: past this the verb answers with what the device did play and says so in the numbers it prints.
    private const long WaitingForTheDeviceMilliseconds = 30_000;

    public static int Run(string[] options, TextWriter output, TextWriter error, DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(error);

        if (AudioOptions.Parse(options) is not { } asked)
        {
            error.WriteLine($"Usage: {Verbs.Audio.Usage}. Got: econ audio {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        PackSet packs;
        try
        {
            packs = PackSet.Open(asked.Sources);
        }
        catch (Exception cannotRead) when (cannotRead is IOException or UnauthorizedAccessException)
        {
            error.WriteLine(cannotRead.Message);
            return ExitCode.EngineError;
        }

        using (packs)
        {
            return Played(asked, packs, defTypes, output, error);
        }
    }

    private static int Played(
        AudioOptions asked, PackSet packs, DefTypeRegistry defTypes, TextWriter output, TextWriter error)
    {
        var mixer = new Mixer(asked.Voices ?? DefaultVoices);
        var sounds = new PackSounds(packs.Lookup, mixer);

        // The tracks hold their files open as they play, so they are closed before the packs they came from.
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]), (defs, faults) =>
        {
            sounds.Load(defs, faults);
            music.Load(defs, faults);
        });
        if (!load.Ok)
        {
            // The faults are the content loader's own and are reported by the verb that reports content:
            // one place says what is wrong with a pack, and this verb says what is playing.
            error.WriteLine(
                $"The packs have {load.Errors.Length} fault(s); run 'econ content validate' over them to see "
                    + "where. Nothing was played.");
            return ExitCode.ContentFaults;
        }

        foreach (var id in asked.Play)
        {
            sounds.Play(id);
        }

        // The first track starts playing; every one after it cross-fades from the one before, which is what
        // a game does when the music changes.
        for (var at = 0; at < asked.Music.Length; at++)
        {
            if (at == 0)
            {
                music.Play(asked.Music[at]);
            }
            else
            {
                music.CrossFadeTo(asked.Music[at], AudioOptions.FadeSeconds);
            }
        }

        if (!asked.OpensADevice)
        {
            Rendered(asked, mixer);
            return Answered(asked, mixer, device: null, output);
        }

        return PlayedOnADevice(asked, mixer, output, error);
    }

    // Opens the machine's own device and lets it take the mix, pumping the device as a host's frame does
    // until it has played the frames the command line asked for. Its own method, never inlined, so a run that
    // names no device loads no SDL at all (Economicon.Cli.csproj; Economicon.Cli.WithoutSdl.Tests).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int PlayedOnADevice(
        AudioOptions asked, Mixer mixer, TextWriter output, TextWriter error)
    {
        using var app = new App(createGpuDevice: false, playSound: true, audioDriver: asked.Backend);
        using var device = new SystemSoundDevice(app);
        if (!device.Play(mixer))
        {
            error.WriteLine(
                "This machine has no playback device to open, so nothing was heard. What was playing is "
                    + "printed all the same: no device is not a failure.");
        }

        var giveUpAt = Environment.TickCount64 + WaitingForTheDeviceMilliseconds;
        while (device.Played < asked.Render && device.Playing && Environment.TickCount64 < giveUpAt)
        {
            device.Pump(AFrameAt144Fps);
            Thread.Yield();
        }

        return Answered(asked, mixer, device, output);
    }

    // Mixes the frames the command line asked for, in blocks of the order a device asks for at a time, and
    // throws the samples away: what a reader wants is what the run did, not the sound itself.
    private static void Rendered(AudioOptions asked, Mixer mixer)
    {
        if (asked.Render == 0)
        {
            return;
        }

        var mixed = new float[RenderBlockFrames * Mixer.Channels];
        for (var frame = 0; frame < asked.Render; frame += RenderBlockFrames)
        {
            mixer.Render(mixed);
        }
    }

    private static int Answered(AudioOptions asked, Mixer mixer, SoundDevice? device, TextWriter output)
    {
        if (asked.AnswersInJson)
        {
            using var written = new MemoryStream();
            AudioStateJson.Write(mixer, device, written, asked.From, asked.Limit);
            JsonAnswer.Write(output, System.Text.Encoding.UTF8.GetString(written.GetBuffer(), 0, (int)written.Length));
        }
        else
        {
            WriteText(asked, mixer, device, output);
        }

        return ExitCode.Ok;
    }

    // The same three lists a person reads, under the lines every bounded listing of the CLI is printed with.
    // Written off the mixer and not off the JSON, because what a person reads of a voice is not the shape
    // the paged answer reader takes: the voices and buses are bounded by the mixer and the packs themselves,
    // and only the refusals are paged.
    private static void WriteText(AudioOptions asked, Mixer mixer, SoundDevice? device, TextWriter output)
    {
        if (device is not null)
        {
            var backend = device.Playing ? SystemSoundDevice.Backend : "none";
            output.WriteLine(FormattableString.Invariant(
                $"device {backend}, played {device.Played} frame(s), {device.Ahead} ahead, {device.Underruns} underrun(s) over {device.UnderrunFrames} frame(s)"));
        }

        output.WriteLine(FormattableString.Invariant(
            $"{Counted.Line(mixer.Playing, "voice", skipped: 0, mixer.Playing)} of {mixer.VoiceLimit}"));
        for (var at = 0; at < mixer.Playing; at++)
        {
            var playing = mixer.PlayingAt(at);
            var bus = BusNamed(mixer.Buses, playing.Bus);
            var repeats = playing.Loops ? "looping" : "once";
            var heard = playing.Volume * mixer.Buses.GainOf(playing.Bus);
            var streaming = playing.Streams
                ? FormattableString.Invariant(
                    $", streaming {playing.Ahead} frames ahead{(playing.Starving ? " and starved" : string.Empty)}")
                : string.Empty;
            output.WriteLine(FormattableString.Invariant(
                $"  {playing.Sound} on {bus} volume {playing.Volume} pitch {playing.Pitch} {repeats}, heard at {heard}{streaming}"));
        }

        output.WriteLine(Counted.Line(mixer.Buses.Count, "bus", "buses", skipped: 0, mixer.Buses.Count));
        for (var at = 0; at < mixer.Buses.Count; at++)
        {
            var bus = mixer.Buses.BusAt(at);
            var muted = mixer.Buses.IsMuted(bus) ? " muted" : string.Empty;
            output.WriteLine(FormattableString.Invariant(
                $"  {mixer.Buses.IdOf(bus)} volume {mixer.Buses.VolumeOf(bus)}{muted} gain {mixer.Buses.GainOf(bus)}"));
        }

        output.WriteLine(FormattableString.Invariant(
            $"{mixer.Starvations} starved stretch(es), {mixer.StarvedFrames} frame(s) of silence"));
        WriteTheRefusals(asked, mixer, output);
    }

    private static void WriteTheRefusals(AudioOptions asked, Mixer mixer, TextWriter output)
    {
        var start = (int)Math.Max(0, Math.Min(asked.From, mixer.Refusals) - mixer.OldestRefusalHeld);
        var shown = Math.Min(asked.Limit, mixer.RefusalsHeld - start);
        output.WriteLine(Counted.Line(
            mixer.Refusals, "sound refused", "sounds refused", mixer.OldestRefusalHeld + start, shown));
        for (var at = start; at < start + shown; at++)
        {
            var refusal = mixer.RefusalAt(at);
            output.WriteLine(FormattableString.Invariant(
                $"  {mixer.OldestRefusalHeld + at} {refusal.Sound}: {refusal.Reason}"));
        }
    }

    // Said of a voice on no bus at all, which is what a mixer with no bus loaded plays a sound under.
    private static string BusNamed(Buses buses, Bus bus) => bus.Exists ? buses.IdOf(bus).ToString() : "no bus";
}
