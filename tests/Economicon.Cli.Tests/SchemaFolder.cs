// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A folder of its own under the machine's temporary folder for a test of <c>econ content schema</c>, with
/// the folder the verb is told to write into one level inside it, so that a test can see whether anything
/// was written outside what it asked for. Removed on dispose, and only when nothing in it sits deeper than
/// that one folder: a recursive delete cannot be undone.
/// </summary>
internal sealed class SchemaFolder : IDisposable
{
    private SchemaFolder(string root) => Root = root;

    /// <summary>The folder the verb's own folder sits in, which the verb is never told about.</summary>
    public string Root { get; }

    /// <summary>Where the verb is told to write. Not made yet: the verb makes it.</summary>
    public string Written => Path.Combine(Root, "schemas");

    public static SchemaFolder Create()
    {
        var root = Path.Combine(Path.GetTempPath(), $"economicon-schema-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return new SchemaFolder(root);
    }

    /// <summary>The files the verb wrote, by name, in ordinal order.</summary>
    public string[] Files() => Directory.Exists(Written)
        ? [.. Directory.GetFiles(Written).Select(Path.GetFileName).Order(StringComparer.Ordinal)!]
        : [];

    /// <summary>Everything under the folder the verb's folder sits in, as paths relative to it.</summary>
    public string[] Everything() =>
        [.. Directory.GetFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Select(entry => Path.GetRelativePath(Root, entry))
            .Order(StringComparer.Ordinal)];

    public string Text(string name) => File.ReadAllText(Path.Combine(Written, name));

    public byte[] Bytes(string name) => File.ReadAllBytes(Path.Combine(Written, name));

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Where(entry => !IsTheVerbsFolder(entry) && !IsAFileOfOneOfTheTwoFolders(entry))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Root}': it holds more than one folder of files: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Root, recursive: true);
    }

    private bool IsTheVerbsFolder(string entry) =>
        Directory.Exists(entry) && string.Equals(entry, Written, StringComparison.Ordinal);

    private bool IsAFileOfOneOfTheTwoFolders(string entry) =>
        File.Exists(entry)
        && Path.GetDirectoryName(entry) is { } holder
        && (string.Equals(holder, Root, StringComparison.Ordinal)
            || string.Equals(holder, Written, StringComparison.Ordinal));
}
