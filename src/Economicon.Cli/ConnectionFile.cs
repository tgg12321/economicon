// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// The file <c>econ serve</c> leaves in its run folder saying where the world it hosts can be reached and
/// with what token (docs/formats/connection-file.md): the address of the listener and this run's token,
/// written so that only the user who started the serve can read it. A client finds a world being served by
/// reading it; the serve deletes it as it ends, so a run folder holding one is a world being served now.
/// </summary>
internal sealed record ConnectionFile(int FormatVersion, string RunId, string Endpoint, string Token)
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

    /// <summary>A token of this run's own, which no other run of this or any other scenario shares.</summary>
    public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

    /// <summary>
    /// Writes the file into <paramref name="folder"/>, readable by nobody but the user serving the world:
    /// the token in it is what lets a client drive that world.
    /// </summary>
    /// <exception cref="IOException">The folder already holds the file, or it cannot be written.</exception>
    public static void Write(RunFolder folder, string endpoint, string token)
    {
        ArgumentNullException.ThrowIfNull(folder);

        var file = new ConnectionFile(Format, folder.RunId, endpoint, token);
        using var stream = CreateForTheCurrentUserOnly(folder.PathOf(Name));
        using var written = new Utf8JsonWriter(stream);
        JsonSerializer.Serialize(written, file, EconJsonContext.Default.ConnectionFile);
    }

    /// <summary>
    /// Deletes the file, because the world it named is no longer being served. A run folder left by a serve
    /// that ended holds everything a run folder holds and not this.
    /// </summary>
    public static void Remove(RunFolder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        File.Delete(folder.PathOf(Name));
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
