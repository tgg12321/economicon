// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>The part of <c>report.json</c> that says what world the run kept.</summary>
internal sealed partial class RunReport
{
    /// <summary>
    /// The world the run was asked to keep: the file it left it in, or no file and the reason there is none.
    /// A run whose tick failed faulted its world, and a faulted world is not a state anything can be
    /// restored from, so the run keeps none and says so rather than ending on the fault (questions.md, A1).
    /// </summary>
    public void Snapshot(string? file, string? why)
    {
        _writer.WriteStartObject("snapshot");
        if (file is null)
        {
            _writer.WriteNull("file");
        }
        else
        {
            _writer.WriteString("file", file);
        }

        if (why is null)
        {
            _writer.WriteNull("why");
        }
        else
        {
            _writer.WriteString("why", why);
        }

        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }
}
