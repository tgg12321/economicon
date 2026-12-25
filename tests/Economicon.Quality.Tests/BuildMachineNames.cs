// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a build must carry nothing of: the folder it was built in, the name of whoever was logged in there
/// and the name of that machine. A player downloads every one of these files, so a build naming a path on
/// someone's PC hands that path to everyone who downloads it, and the same commit packed on two machines
/// would not be the same download.
/// </summary>
internal static class BuildMachineNames
{
    /// <summary>How a name may be written in a file: as plain text, and as the two bytes a character takes
    /// in a Windows version resource.</summary>
    private static readonly Encoding[] AsWritten = [Encoding.UTF8, Encoding.Unicode];

    /// <summary>
    /// The name this repository signs its own work with. Every build carries it on purpose, in the same
    /// words on every machine, so it is not the logged-in name even where the two read alike. Read from the
    /// repository rather than written down a second time here.
    /// </summary>
    private static readonly string TheAuthor = DeclaredAuthor();

    /// <summary>
    /// Every file under <paramref name="folder"/> that names the machine it was packed on, as
    /// "&lt;file&gt;: &lt;what it names&gt;". Empty is a build that could have come from anywhere.
    /// </summary>
    internal static IReadOnlyList<string> NamedUnder(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .SelectMany(file => NamedIn(File.ReadAllBytes(file))
                .Select(name => $"{Path.GetRelativePath(folder, file).Replace('\\', '/')}: {name}"))];

    private static string[] NamedIn(byte[] bytes) => [.. Names().Where(name => Holds(bytes, name))];

    private static IEnumerable<string> Names() =>
        [Worktree.Root, Environment.UserName, Environment.MachineName];

    /// <summary>
    /// Whether <paramref name="bytes"/> holds <paramref name="name"/> however it was written: in either
    /// encoding, and with every way of writing a separator a file may have used - as it came, with the other
    /// system's separator, and with each one doubled the way JSON escapes it.
    /// </summary>
    private static bool Holds(byte[] bytes, string name) =>
        Separations(name).Any(written => AsWritten.Any(
            encoding => Holds(bytes, encoding.GetBytes(written), encoding.GetBytes(TheAuthor))));

    private static IEnumerable<string> Separations(string name) =>
        new[]
        {
            name.Replace('\\', '/'),
            name.Replace('/', '\\'),
            name.Replace('/', '\\').Replace("\\", @"\\", StringComparison.Ordinal),
        }.Distinct(StringComparer.Ordinal);

    // A hit the author's name covers is the signature, not the machine: the two read alike when the person
    // logged in is the person the work is signed by, so every hit is read in the text around it.
    private static bool Holds(byte[] bytes, byte[] needle, byte[] author)
    {
        var from = 0;
        while (from <= bytes.Length - needle.Length)
        {
            var at = bytes.AsSpan(from).IndexOf(needle);
            if (at < 0)
            {
                return false;
            }

            at += from;
            if (!CoveredBy(author, bytes, at, needle.Length))
            {
                return true;
            }

            from = at + 1;
        }

        return false;
    }

    private static bool CoveredBy(byte[] author, byte[] bytes, int at, int length)
    {
        if (author.Length < length)
        {
            return false;
        }

        var from = Math.Max(0, at + length - author.Length);
        var until = Math.Min(bytes.Length, at + author.Length);
        return bytes.AsSpan(from, until - from).IndexOf(author) >= 0;
    }

    private static string DeclaredAuthor()
    {
        const string Opening = "<Authors>";
        const string Closing = "</Authors>";
        var props = File.ReadAllText(Path.Combine(Worktree.Root, "Directory.Build.props"));
        var from = props.IndexOf(Opening, StringComparison.Ordinal);
        var until = props.IndexOf(Closing, StringComparison.Ordinal);
        return from >= 0 && until > from
            ? props[(from + Opening.Length)..until]
            : throw new InvalidOperationException(
                "Directory.Build.props declares no Authors to tell a signature from a logged-in name.");
    }
}
