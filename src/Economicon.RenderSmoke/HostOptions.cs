// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.RenderSmoke;

/// <summary>
/// What the command line asks of a hosted run. Control is off unless a run folder is named: a host nobody
/// wants to drive serves nothing.
/// </summary>
internal sealed record HostOptions(bool Visible, string? ControlFolder)
{
    public const string Usage = "Usage: Economicon.RenderSmoke --host [--visible] [--control <run folder>]";

    /// <summary>Reads a hosted command line, or gives null for one that does not fit <see cref="Usage"/>.</summary>
    public static HostOptions? Parse(ReadOnlySpan<string> args)
    {
        var options = new HostOptions(Visible: false, ControlFolder: null);
        while (args.Length > 0)
        {
            switch (args)
            {
                case ["--visible", ..]:
                    options = options with { Visible = true };
                    args = args[1..];
                    break;
                case ["--control", var folder, ..] when !string.IsNullOrWhiteSpace(folder):
                    options = options with { ControlFolder = folder };
                    args = args[2..];
                    break;
                default:
                    return null;
            }
        }

        return options;
    }
}
