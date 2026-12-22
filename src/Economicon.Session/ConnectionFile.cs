// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;

namespace Economicon.Session;

/// <summary>
/// The file <c>econ serve</c> leaves in its run folder saying where the world it hosts can be reached and
/// with what token (docs/formats/connection-file.md): the address of the listener and this run's token,
/// written so that only the user who started the serve can read it. A client finds a world being served by
/// reading it; the serve deletes it as it ends, so a run folder holding one is a world being served now.
/// </summary>
public sealed record ConnectionFile(int FormatVersion, string RunId, string Endpoint, string Token)
{
    /// <summary>The name the file has in the run folder.</summary>
    public const string Name = "control.json";

    /// <summary>The version of the format, written into the file and raised when its shape changes.</summary>
    public const int Format = 1;

    // 32 bytes of randomness, which is what a token guarding a localhost listener needs to be beyond
    // guessing, written as the 43 base64url characters they fit in.
    private const int TokenBytes = 32;

    // What FileStream itself takes as a buffer when it is given no size of its own.
    private const int WriteBufferBytes = 4096;

    // The name the file is written under before it is renamed into place: a client watching the run folder
    // may try to read control.json the moment it appears, and a file that is created and then filled is for
    // that moment empty and locked against readers. A rename is one step, so the name never names a
    // half-written file.
    private const string WhileItIsWritten = Name + ".writing";

    // Windows publishes a file by renaming it into place and withdraws it by unlinking it, and for the
    // moment either takes, the name is there and opening it says the file is in use by another process
    // (measured: 2,267 of 20,000 reads of a file renamed into place and deleted again, progress.md T3). A
    // reader waits that moment out, and no longer: a name that stays unreadable is a world not being served,
    // which a client is told at once rather than after a wait.
    private static readonly TimeSpan WhileAServeHoldsIt = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// How a client holds the file while it reads it: sharing its deletion, so that the serve can withdraw
    /// the file in the middle of the read. Windows refuses to unlink a file a reader holds any other way, and
    /// how long a reader holds it is the reader's scheduling and not the serve's to wait out: under load a
    /// read meant to take 300 ms took 1,541 ms, and a serve waiting a second for it left the file behind in 3
    /// runs of 20 (progress.md T16). Sharing deletion, the unlink takes at once and the client goes on reading
    /// the bytes it opened.
    /// </summary>
    public const FileShare SharedSoTheServeCanWithdrawIt = FileShare.ReadWrite | FileShare.Delete;

    // What is left of the wait once a client cannot block the unlink: another program that opened the file
    // without sharing its deletion -- an editor, a scanner, the owner reading it -- still can, and is given a
    // moment to let go. Nothing is waiting on this: the world has already stopped and the serve is on its way
    // out.
    private static readonly TimeSpan WhileAnotherProgramHoldsIt = TimeSpan.FromSeconds(1);

    /// <summary>A token of this run's own, which no other run of this or any other scenario shares.</summary>
    public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

    /// <summary>
    /// The file in this run folder, or null when there is none to read: no world is being served out of it.
    /// </summary>
    /// <exception cref="JsonException">The file is there but is not this format.</exception>
    public static ConnectionFile? ReadFrom(string runFolder)
    {
        var path = Path.Combine(runFolder, Name);
        string? text = null;
        return SpinWait.SpinUntil(() => (text = TheFileIfItOpens(path)) is not null, WhileAServeHoldsIt)
            ? JsonSerializer.Deserialize(text!, ControlJson.Default.ConnectionFile)
            : null;
    }

    /// <summary>
    /// The run folder of the newest world being served out of <paramref name="runsFolder"/>, or null when
    /// none of its runs holds a connection file. Run folders are named for the second their run started, so
    /// the greatest name is the newest run; two serves of the same second are told apart by the folder's own
    /// random digits, and by naming the run folder outright.
    /// </summary>
    public static string? NewestServedIn(string runsFolder)
    {
        if (!Directory.Exists(runsFolder))
        {
            return null;
        }

        return Directory.EnumerateDirectories(runsFolder)
            .Where(run => File.Exists(Path.Combine(run, Name)))
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>
    /// Writes the file into <paramref name="runFolder"/>, readable by nobody but the user serving the world:
    /// the token in it is what lets a client drive that world.
    /// </summary>
    /// <exception cref="IOException">The folder already holds the file, or it cannot be written.</exception>
    public static void Write(string runFolder, string runId, string endpoint, string token)
    {
        ArgumentNullException.ThrowIfNull(runFolder);

        var file = new ConnectionFile(Format, runId, endpoint, token);
        var beingWritten = Path.Combine(runFolder, WhileItIsWritten);
        using (var stream = CreateForTheCurrentUserOnly(beingWritten))
        using (var written = new Utf8JsonWriter(stream))
        {
            JsonSerializer.Serialize(written, file, ControlJson.Default.ConnectionFile);
        }

        // The permissions went on at creation and travel with the file, so what appears under the final name
        // is already closed to other users.
        File.Move(beingWritten, Path.Combine(runFolder, Name));
    }

    /// <summary>
    /// Deletes the file, because the world it named is no longer being served. A run folder left by a serve
    /// that ended holds everything a run folder holds and not this. A client reading the file cannot hold up
    /// the unlink (<see cref="SharedSoTheServeCanWithdrawIt"/>); another program that holds it open any other
    /// way is given a moment to let go, and if it never does the file stays behind rather than take down the
    /// run that is ending (the folder is never reused, so nothing of a later run meets it).
    /// </summary>
    public static void Remove(string runFolder)
    {
        ArgumentNullException.ThrowIfNull(runFolder);

        var path = Path.Combine(runFolder, Name);
        _ = SpinWait.SpinUntil(() => ItIsGoneIfNothingHoldsIt(path), WhileAnotherProgramHoldsIt);
    }

    private static bool ItIsGoneIfNothingHoldsIt(string path)
    {
        try
        {
            // Deleting a name that is not there is already done, so this is also how the retry ends.
            File.Delete(path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string? TheFileIfItOpens(string path)
    {
        try
        {
            using var file = new StreamReader(
                path,
                new FileStreamOptions
                {
                    Mode = FileMode.Open,
                    Access = FileAccess.Read,
                    Share = SharedSoTheServeCanWithdrawIt,
                });
            return file.ReadToEnd();
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            // A file being unlinked is, until the unlink takes, open to nobody: Windows denies the open
            // rather than report it in use. A name a client cannot read is a world not being served.
            return null;
        }
    }

    private static FileStream CreateForTheCurrentUserOnly(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return CreateAllowingOnlyTheCurrentWindowsUser(path);
        }

        // The mode goes on at creation, so the file is never for a moment one another user could open and
        // then read the token out of.
        return new FileStream(
            path,
            new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
            });
    }

    [SupportedOSPlatform("windows")]
    private static FileStream CreateAllowingOnlyTheCurrentWindowsUser(string path)
    {
        using var me = WindowsIdentity.GetCurrent();
        var user = me.User
            ?? throw new InvalidOperationException(
                $"Cannot write '{Name}': the current Windows user '{me.Name}' has no security identifier.");

        // Protected and inheritance dropped: whatever the runs folder lets others do, this file lets only
        // the user who started the serve do anything at all.
        var onlyMe = new FileSecurity();
        onlyMe.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        onlyMe.AddAccessRule(
            new FileSystemAccessRule(user, FileSystemRights.FullControl, AccessControlType.Allow));
        return new FileInfo(path).Create(
            FileMode.CreateNew,
            FileSystemRights.FullControl,
            FileShare.None,
            WriteBufferBytes,
            FileOptions.None,
            onlyMe);
    }
}
