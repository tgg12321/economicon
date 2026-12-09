// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.RenderSmoke;

/// <summary>What the command line asks of a run.</summary>
internal sealed record SmokeOptions(string? GpuDriver, int Width, int Height, int ClearsPerFrame, string Report)
{
    public const string Usage =
        "Usage: Economicon.RenderSmoke [--size <width>x<height>] [--clears <per frame>] [--gpu-driver <name>] [--report <file>]";

    // The size the engine's frame budget is stated at.
    private const int DefaultWidth = 2560;
    private const int DefaultHeight = 1440;

    /// <summary>Reads a command line, or gives null for one that does not fit <see cref="Usage"/>.</summary>
    public static SmokeOptions? Parse(ReadOnlySpan<string> args)
    {
        // Under runs, which git ignores, as econ's own run folders are.
        var options = new SmokeOptions(
            GpuDriver: null, DefaultWidth, DefaultHeight, ClearsPerFrame: 1,
            Path.Combine("runs", "render-smoke", "report.json"));
        while (args.Length > 0)
        {
            switch (args)
            {
                case ["--size", var size, ..] when TryParseSize(size, out var width, out var height):
                    options = options with { Width = width, Height = height };
                    break;
                case ["--clears", var count, ..] when TryParseLength(count, out var clears):
                    options = options with { ClearsPerFrame = clears };
                    break;
                case ["--gpu-driver", var name, ..]:
                    options = options with { GpuDriver = name };
                    break;
                case ["--report", var file, ..]:
                    options = options with { Report = file };
                    break;
                default:
                    return null;
            }

            args = args[2..];
        }

        return options;
    }

    private static bool TryParseSize(string size, out int width, out int height)
    {
        (width, height) = (0, 0);
        return size.Split('x') is [var first, var second]
            && TryParseLength(first, out width)
            && TryParseLength(second, out height);
    }

    // A whole number above zero, digits only: no sign, no spaces.
    private static bool TryParseLength(string text, out int length) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out length) && length > 0;
}
