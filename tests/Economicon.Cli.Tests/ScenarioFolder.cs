// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for a test's scenario files, removed on dispose, and
/// only if it holds nothing but the files the test wrote: a recursive delete cannot be undone.
/// </summary>
internal sealed class ScenarioFolder : IDisposable
{
    private readonly List<string> _written = [];

    private ScenarioFolder(string path) => Path = path;

    public string Path { get; }

    public static ScenarioFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-scenario-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new ScenarioFolder(path);
    }

    /// <summary>Writes a scenario file of this text, as UTF-8 without a byte order mark, and answers its path.</summary>
    public string Write(string text) => Write(text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    /// <summary>Writes a scenario file of this text in the given encoding, and answers its path.</summary>
    public string Write(string text, Encoding encoding)
    {
        var path = System.IO.Path.Combine(Path, $"scenario-{_written.Count}.json");
        File.WriteAllText(path, text, encoding);
        _written.Add(path);
        return path;
    }

    /// <summary>Writes a file of these bytes under this name, and answers its path.</summary>
    public string WriteBytes(string name, byte[] bytes)
    {
        var path = System.IO.Path.Combine(Path, name);
        File.WriteAllBytes(path, bytes);
        _written.Add(path);
        return path;
    }

    /// <summary>The path a scenario file of this name would have, whether it was written or not.</summary>
    public string PathOf(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !_written.Contains(entry, StringComparer.Ordinal))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than the files written to it: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Path, recursive: true);
    }
}
