// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Mercator.Host;

/// <summary>H.264 in an .mp4 by an ffmpeg the player has, run as a program of its own and fed the pictures.</summary>
internal sealed class FfmpegVideoEncoder : VideoEncoder
{
    private const string UsualName = "ffmpeg";
    private const int SecondsItMayHoldBack = 3;
    private const int MostLinesOfItsErrorsKept = 5;

    private readonly Process _ffmpeg;
    private readonly byte[] _picture;
    private readonly Queue<string> _errors = new();
    private long _next;
    private long _written;
    private bool _ended;

    internal FfmpegVideoEncoder(RecordingPlan plan)
        : base(plan)
    {
        var program = Find(plan.Settings.FfmpegProgram ?? UsualName);
        Name = $"ffmpeg at {program}";
        _picture = new byte[Nv12Picture.BytesOf(plan.Width, plan.Height)];
        _ffmpeg = new Process { StartInfo = HowToRun(program) };
        _ffmpeg.ErrorDataReceived += (_, line) => Keep(line.Data);
        try
        {
            _ffmpeg.Start();
            _ffmpeg.BeginErrorReadLine();
        }
        catch (Win32Exception refused)
        {
            _ended = true;
            _ffmpeg.Dispose();
            throw new IOException($"Could not run {program}: {refused.Message}", refused);
        }
    }

    internal override string Name { get; }

    internal override (long Written, long MayFollow) Bytes =>
        (_written, (long)Plan.BitsPerSecond / 8 * SecondsItMayHoldBack);

    internal override void Write(ReadOnlySpan<byte> rgba, long number)
    {
        RepeatUpTo(number);
        Nv12Picture.Convert(rgba, Plan.Width, Plan.Height, _picture);
        Send();
        if (_next % Plan.Rate == 0)
        {
            _written = new FileInfo(Unfinished).Length;
        }
    }

    internal override void Finish(long end)
    {
        RepeatUpTo(end);
        _ffmpeg.StandardInput.Close();
        _ffmpeg.WaitForExit();
        _ended = true;
        if (_ffmpeg.ExitCode != 0)
        {
            throw new IOException($"ffmpeg gave up: {WhatItSaid}");
        }
    }

    public override void Dispose()
    {
        if (!_ended)
        {
            _ended = true;
            _ffmpeg.Kill(entireProcessTree: true);
            _ffmpeg.WaitForExit();
        }

        _ffmpeg.Dispose();
    }

    private string WhatItSaid
    {
        get
        {
            lock (_errors)
            {
                return _errors.Count == 0 ? "it said nothing" : string.Join(" ", _errors);
            }
        }
    }

    private void RepeatUpTo(long number)
    {
        while (_next > 0 && _next < number)
        {
            Send();
        }
    }

    private void Send()
    {
        try
        {
            _ffmpeg.StandardInput.BaseStream.Write(_picture);
        }
        catch (IOException closed)
        {
            _ffmpeg.WaitForExit();
            _ended = true;
            throw new IOException($"ffmpeg gave up: {WhatItSaid}", closed);
        }

        _next++;
    }

    private void Keep(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        lock (_errors)
        {
            _errors.Enqueue(line.Trim());
            if (_errors.Count > MostLinesOfItsErrorsKept)
            {
                _errors.Dequeue();
            }
        }
    }

    private ProcessStartInfo HowToRun(string program)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };
        var bits = Plan.BitsPerSecond;
        string[] arguments =
        [
            "-hide_banner", "-loglevel", "error", "-y",
            "-f", "rawvideo", "-pix_fmt", "nv12", "-s", $"{Number(Plan.Width)}x{Number(Plan.Height)}",
            "-r", Number(Plan.Rate), "-i", "pipe:0",
            "-c:v", "h264", "-pix_fmt", "yuv420p", "-g", Number(Plan.KeyframeEvery),
            "-b:v", Number(bits), "-maxrate", Number(bits * 2L), "-bufsize", Number(bits * 2L),
            "-color_range", "tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
            "-movflags", "+faststart", "-f", "mp4", Unfinished,
        ];
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A bare name is looked for on PATH alone, never in the folder the game happens to run in.</summary>
    private static string Find(string program)
    {
        if (program.Contains(Path.DirectorySeparatorChar) || program.Contains(Path.AltDirectorySeparatorChar))
        {
            return File.Exists(program)
                ? Path.GetFullPath(program)
                : throw new IOException($"There is no ffmpeg at {program}.");
        }

        var name = OperatingSystem.IsWindows() && !Path.HasExtension(program) ? program + ".exe" : program;
        var folders = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var folder in folders.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var found = Path.Combine(folder, name);
            if (Path.IsPathFullyQualified(found) && File.Exists(found))
            {
                return found;
            }
        }

        throw new IOException($"There is no {program} on PATH.");
    }
}
