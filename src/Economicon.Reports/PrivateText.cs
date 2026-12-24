// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Reports;

/// <summary>
/// The text a report never carries and what stands in its place: the folders of the person at the PC, the
/// name they are signed in as, the name of the machine, and any secret the run handed over. A report is a
/// file the owner may send on (goal.md, "Private by default"), so everything that reaches one from outside
/// the report itself - a path it names, the message of an error, a line of the run's log, the commands it was
/// recording - goes through one of these first.
/// </summary>
/// <remarks>
/// <para>
/// A path under one of the folders named here comes out under that name instead
/// (<c>&lt;home&gt;/saves/harvest.esav</c>), which is also what lets a report be moved and still read: its own
/// files sit beside the manifest and everything else it names is under a root a reader puts back with
/// <see cref="Resolved"/>.
/// </para>
/// <para>
/// What the machine is asked is asked once, while the process is still well, as the machine's own facts are:
/// a dying process must not have to ask the operating system anything to write its report. A secret is added
/// as the run comes by it - a listener's token is made long after the guard is installed - so the list is one
/// reference, written and read, and a crash on any thread sees whatever was added last.
/// </para>
/// </remarks>
internal sealed class PrivateText
{
    /// <summary>What stands in the report for the folder the system keeps temporary files in.</summary>
    internal const string TempFolder = "<temp>";

    /// <summary>What stands in the report for the home folder of the person at the PC.</summary>
    internal const string HomeFolder = "<home>";

    /// <summary>What stands in the report for the name that person is signed in as.</summary>
    internal const string UserName = "<user>";

    /// <summary>What stands in the report for the name of the machine.</summary>
    internal const string MachineName = "<machine>";

    /// <summary>What stands in the report for a secret the run was holding.</summary>
    internal const string Secret = "<secret>";

    /// <summary>
    /// Whether this system answers the same folder, the same signed-in person and the same machine whatever
    /// case they were asked for. Where it does, private text reaches a report in a case nothing here chose -
    /// a path a game or a command line wrote lower-cased, a name a library upper-cased - and must be kept
    /// out all the same; where it does not, two cases are two folders and two users, and folding case would
    /// replace ordinary words the report is wanted for. Which systems are which is what .NET itself compares
    /// paths by.
    /// </summary>
    internal static bool TheSystemIgnoresCase { get; } =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    /// <summary>
    /// How short a name is left alone. A name of one or two characters cannot be told from ordinary words,
    /// and replacing every "al" in a log would cost the evidence the report is for; such a name is no longer
    /// identifying on its own either, and the folders it appears in are replaced whole whatever it is.
    /// </summary>
    private const int ShortestNameReplaced = 3;

    // Replaced in this order, so that the longer of two folders that lie inside each other wins: on Windows
    // the temporary folder is under the home folder, and the home folder holds the user's name.
    private Replacement[] _replacements;

    private PrivateText(Replacement[] replacements) => _replacements = replacements;

    /// <summary>
    /// What this machine would give away: its temporary folder, the home folder of whoever is signed in,
    /// their name and the machine's name. A fact the system answers nothing for is left out.
    /// </summary>
    internal static PrivateText OfThisMachine() =>
        new(
        [
            .. Folder(Path.GetTempPath(), TempFolder),
            .. Folder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), HomeFolder),
            .. Name(Environment.UserName, UserName),
            .. Name(Environment.MachineName, MachineName),
        ]);

    /// <summary>
    /// Nothing replaced at all, for a file in the reports folder that is no report: the marker a run leaves
    /// behind is this engine's own working file and names the log and the save a later start has to open.
    /// </summary>
    internal static PrivateText NothingToReplace() => new([]);

    /// <summary>
    /// Also keeps <paramref name="secret"/> out of every report from now on: a run hands over the token its
    /// control listener is guarded with, or anything else it holds that a report must not carry.
    /// </summary>
    internal void AlsoNever(string secret)
    {
        if (secret.Length == 0)
        {
            return;
        }

        var already = Volatile.Read(ref _replacements);
        // As it was handed over and in no other case: a token is random bytes written as text, where a
        // letter in the other case is a different token this run never held.
        Volatile.Write(ref _replacements, [.. already, .. Found(secret, Secret, ignoringCase: false)]);
    }

    /// <summary>
    /// <paramref name="text"/> with every private piece of it replaced: what the manifest writes goes
    /// through here before it is written, while it is still a string and not yet JSON.
    /// </summary>
    internal string? ReplacedIn(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var left = text;
        foreach (var replacement in Volatile.Read(ref _replacements))
        {
            left = left.Replace(replacement.Find, replacement.With, replacement.Comparison);
        }

        return left;
    }

    /// <summary>
    /// Writes <paramref name="from"/> to <paramref name="to"/> with every private piece of it replaced, and
    /// answers how many bytes at the end it could not decide about: they may be the start of something to
    /// replace and are neither written nor lost, but handed in again with whatever follows them. With
    /// <paramref name="nothingFollows"/> there is nothing more to come and everything is written.
    /// </summary>
    internal int ReplacedInto(ReadOnlySpan<byte> from, Stream to, bool nothingFollows)
    {
        var replacements = Volatile.Read(ref _replacements);
        var written = 0;
        var at = 0;
        while (at < from.Length)
        {
            var found = TheOneStartingAt(replacements, from[at..]);
            if (found is not null)
            {
                to.Write(from[written..at]);
                to.Write(found.WithBytes);
                at += found.FindBytes.Length;
                written = at;
            }
            else if (!nothingFollows && MayBeTheStartOfOne(replacements, from[at..]))
            {
                break;
            }
            else
            {
                at++;
            }
        }

        to.Write(from[written..at]);
        return from.Length - at;
    }

    /// <summary>
    /// <paramref name="path"/> as this machine reads it: a path a report wrote under one of the names above
    /// is put back under the folder that name stands for, and anything else is answered as it is. What a
    /// report says about a run on another machine is only as good as the folders here, which is why a report
    /// keeps its own files beside its manifest rather than naming them from a root.
    /// </summary>
    internal static string Resolved(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path
            .Replace(TempFolder, Trimmed(Path.GetTempPath()), StringComparison.Ordinal)
            .Replace(
                HomeFolder,
                Trimmed(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
                StringComparison.Ordinal);
    }

    private static Replacement? TheOneStartingAt(Replacement[] replacements, ReadOnlySpan<byte> rest)
    {
        foreach (var replacement in replacements)
        {
            if (replacement.StartsAt(rest))
            {
                return replacement;
            }
        }

        return null;
    }

    // The end of what was handed in holds the first bytes of something to replace, and what comes after it
    // decides whether the rest of it follows.
    private static bool MayBeTheStartOfOne(Replacement[] replacements, ReadOnlySpan<byte> rest)
    {
        foreach (var replacement in replacements)
        {
            if (replacement.CouldStartAt(rest))
            {
                return true;
            }
        }

        return false;
    }

    // A folder the system named, without the separator it may end with, so that what lies under it reads as
    // <temp>/harvest.esav rather than <temp>//harvest.esav.
    // Written with either separator: both are separators on Windows, and a game, a mod or a command line
    // hands over whichever one it was given.
    private static Replacement[] Folder(string path, string instead)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return [];
        }

        var asTheSystemGivesIt = Trimmed(path);
        var withTheOtherSeparator = asTheSystemGivesIt.Replace(
            Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return withTheOtherSeparator.Equals(asTheSystemGivesIt, StringComparison.Ordinal)
            ? Found(asTheSystemGivesIt, instead, TheSystemIgnoresCase)
            : [
                .. Found(asTheSystemGivesIt, instead, TheSystemIgnoresCase),
                .. Found(withTheOtherSeparator, instead, TheSystemIgnoresCase),
            ];
    }

    private static Replacement[] Name(string name, string instead) =>
        string.IsNullOrWhiteSpace(name) || name.Length < ShortestNameReplaced
            ? []
            : Found(name, instead, TheSystemIgnoresCase);

    // Both the text itself and the text as a JSON string holds it: the log beside the manifest and the
    // manifest of an earlier build are JSON, where every backslash of a Windows path is written twice, and a
    // search for the path as the system gives it would walk straight past it.
    private static Replacement[] Found(string text, string instead, bool ignoringCase)
    {
        var asJsonHoldsIt = text.Replace("\\", "\\\\", StringComparison.Ordinal);
        return asJsonHoldsIt.Equals(text, StringComparison.Ordinal)
            ? [new Replacement(text, instead, ignoringCase)]
            : [
                new Replacement(asJsonHoldsIt, instead, ignoringCase),
                new Replacement(text, instead, ignoringCase),
            ];
    }

    private static string Trimmed(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    /// <summary>
    /// One piece of private text and what stands in its place, in both the forms a report is written in.
    /// </summary>
    private sealed record Replacement(string Find, string With, bool IgnoringCase)
    {
        internal byte[] FindBytes { get; } = Encoding.UTF8.GetBytes(Find);

        internal byte[] WithBytes { get; } = Encoding.UTF8.GetBytes(With);

        internal StringComparison Comparison { get; } =
            IgnoringCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        /// <summary>True when <paramref name="rest"/> begins with this piece of private text.</summary>
        internal bool StartsAt(ReadOnlySpan<byte> rest) =>
            rest.Length >= this.FindBytes.Length
            && this.TheSame(rest[..this.FindBytes.Length], this.FindBytes);

        /// <summary>
        /// True when <paramref name="rest"/> is the beginning of this piece of private text and no more, so
        /// that whatever is written after it decides whether the rest of it follows.
        /// </summary>
        internal bool CouldStartAt(ReadOnlySpan<byte> rest) =>
            rest.Length < this.FindBytes.Length
            && this.TheSame(rest, this.FindBytes.AsSpan(0, rest.Length));

        // Byte for byte, with a letter of the English alphabet answered in either case where this piece is
        // matched that way. A letter outside it - an accented one, another script - is matched as it stands:
        // folding those takes a case table, and a dying process writing its report has no business building
        // one. The manifest, which is still strings when it is written, folds them all (Comparison).
        private bool TheSame(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
        {
            if (!this.IgnoringCase)
            {
                return left.SequenceEqual(right);
            }

            for (var at = 0; at < left.Length; at++)
            {
                if (Lowered(left[at]) != Lowered(right[at]))
                {
                    return false;
                }
            }

            return true;
        }

        private static byte Lowered(byte letter) =>
            letter is >= (byte)'A' and <= (byte)'Z' ? (byte)(letter - 'A' + 'a') : letter;
    }
}
