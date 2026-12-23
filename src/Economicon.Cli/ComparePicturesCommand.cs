// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The verb <c>econ compare-pictures &lt;reference&gt; &lt;actual&gt; [--json] [--difference &lt;file&gt;]</c>:
/// decodes both pictures and holds them to exact pixel equality, which is how a render in CI is judged against
/// the reference stored for that machine (work/m4-sample-ci/goal.md). The pictures are decoded rather than
/// compared as bytes: two encoders, or one encoder on two platforms, can write the same pixels as different
/// files, and it is the pixels the goal is about.
/// </summary>
internal static class ComparePicturesCommand
{
    private const int BytesPerPixel = 4;
    private const byte Opaque = 255;

    // What each of the two pictures is called in a message about it, so a failure says which one it is.
    private const string TheReference = "reference";
    private const string TheRender = "rendered";

    public static int Run(string[] options, VerbHost host)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(host);

        if (options is not [var reference, var actual, .. var rest]
            || IsAnOption(reference)
            || IsAnOption(actual)
            || WhatItWasAskedFor(rest) is not { } asked)
        {
            host.Error.WriteLine(
                $"Usage: {Verbs.ComparePictures.Usage}. Got: econ compare-pictures {string.Join(' ', options)}");
            return ExitCode.UsageError;
        }

        var decoder = new PngDecoder();
        if (Decoded(decoder, reference, TheReference, host.Error) is not { } stored
            || Decoded(decoder, actual, TheRender, host.Error) is not { } drawn)
        {
            return ExitCode.EngineError;
        }

        var comparison = PictureComparison.Of(reference, actual, stored, drawn);
        if (comparison.Verdict == PictureVerdict.PixelsDiffer && asked.Difference is { } difference)
        {
            if (!Drawn(difference, stored, drawn, host.Error))
            {
                return ExitCode.EngineError;
            }

            comparison = comparison with { DifferencePicture = difference };
        }

        Report(comparison, asked.Json, host.Output);

        return comparison.TheExitCode();
    }

    // A word in a picture's place that starts with a dash is a mistyped option, not a file nothing is named.
    private static bool IsAnOption(string word) => word.StartsWith('-');

    /// <summary>What the options after the two pictures asked for, or none where one is not this verb's.</summary>
    private static PicturesToCompare? WhatItWasAskedFor(string[] rest)
    {
        string? difference = null;
        var json = false;
        var left = rest.AsSpan();
        while (left.Length > 0)
        {
            switch (left)
            {
                case ["--json", ..]:
                    json = true;
                    left = left[1..];
                    break;
                case ["--difference", var file, ..] when !IsAnOption(file):
                    difference = file;
                    left = left[2..];
                    break;
                default:
                    return null;
            }
        }

        return new PicturesToCompare(json, difference);
    }

    // The picture at that path, or none, having said why not: a missing file and a file that is not a PNG
    // this engine reads are different failures and each names the picture it was looking for.
    private static PngImage? Decoded(PngDecoder decoder, string path, string whichOne, TextWriter error)
    {
        try
        {
            using var file = File.OpenRead(path);
            return decoder.Read(file, path);
        }
        catch (FileNotFoundException)
        {
            error.WriteLine($"The {whichOne} picture '{path}' is not there.");
        }
        catch (DirectoryNotFoundException)
        {
            error.WriteLine($"The {whichOne} picture '{path}' is not there.");
        }
        catch (PngFormatException failure)
        {
            error.WriteLine($"The {whichOne} picture '{path}' could not be read: {failure.Message}");
        }
        catch (IOException failure)
        {
            error.WriteLine($"The {whichOne} picture '{path}' could not be read: {failure.Message}");
        }
        catch (UnauthorizedAccessException failure)
        {
            error.WriteLine($"The {whichOne} picture '{path}' could not be read: {failure.Message}");
        }

        return null;
    }

    // The difference of the two pictures as a picture of its own, written only where they differ at all.
    private static bool Drawn(string path, PngImage stored, PngImage drawn, TextWriter error)
    {
        var difference = new byte[stored.Width * stored.Height * BytesPerPixel];
        Subtract(stored.Pixels.Span, drawn.Pixels.Span, difference);
        try
        {
            using var file = File.Create(path);
            new PngEncoder().WriteRgba(file, stored.Width, stored.Height, difference);
            return true;
        }
        catch (IOException failure)
        {
            error.WriteLine($"The difference picture could not be written to '{path}': {failure.Message}");
        }
        catch (UnauthorizedAccessException failure)
        {
            error.WriteLine($"The difference picture could not be written to '{path}': {failure.Message}");
        }

        return false;
    }

    // Every channel's distance from the other picture's, opaque throughout: a difference of nothing is black,
    // and the pixels that moved stand out against it whatever the render's own alpha was.
    private static void Subtract(ReadOnlySpan<byte> stored, ReadOnlySpan<byte> drawn, Span<byte> difference)
    {
        for (var at = 0; at < difference.Length; at++)
        {
            difference[at] = (at + 1) % BytesPerPixel == 0
                ? Opaque
                : (byte)(stored[at] > drawn[at] ? stored[at] - drawn[at] : drawn[at] - stored[at]);
        }
    }

    private static void Report(PictureComparison comparison, bool json, TextWriter output)
    {
        if (!json)
        {
            comparison.WriteTo(output);
            return;
        }

        // The line ends with the one byte this program writes and not with the newline the writer or the
        // platform would choose, as econ hash-trail does: CI compares this output too.
        output.Write(JsonSerializer.Serialize(comparison, EconJsonContext.Default.PictureComparison));
        output.Write('\n');
    }

    private sealed record PicturesToCompare(bool Json, string? Difference);
}
