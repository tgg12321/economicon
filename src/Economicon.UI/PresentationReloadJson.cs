// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes what a game in mod-development mode has made of the saves in its pack folders as JSON, so an agent
/// reads its reloads with no window open (.claude/rules/visibility.md): how many saves were seen, how many
/// reads they came to and how many reached the screen, what the last refused read reported with its pack,
/// file and line, and the look and wording in use - which, after a refused read, is the one the mistake was
/// turned away in favour of. How far the switch under way has got is <see cref="PresentationSwitchJson"/>'s.
/// </summary>
public static class PresentationReloadJson
{
    /// <summary>Writes the reloads as one JSON object.</summary>
    /// <param name="reload">The reload to report on.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public static void Write(PresentationReload reload, Stream output)
    {
        ArgumentNullException.ThrowIfNull(reload);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("savesSeen", reload.SavesSeen);
        writer.WriteNumber("reads", reload.Reads);
        writer.WriteNumber("reloads", reload.Reloads);
        if (reload.TheLastFault is { } fault)
        {
            writer.WritePropertyName("fault");
            fault.WriteJson(writer);
        }
        else
        {
            writer.WriteNull("fault");
        }

        PresentationSwitchJson.WriteTheSetInUse(writer, reload.InUse);
        writer.WriteEndObject();
    }
}
