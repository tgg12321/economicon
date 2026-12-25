// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// The committed sound files a reader is held to, which travel beside the test binary. How each was written
/// is in work/engine-audio/progress.md.
/// </summary>
internal static class Fixture
{
    /// <summary>The file's path beside the test binary.</summary>
    public static string PathOf(string file) =>
        Path.Combine(TestContext.CurrentContext.TestDirectory, "sounds", file);

    /// <summary>The whole file, for a reader that takes bytes.</summary>
    public static byte[] Bytes(string file) => File.ReadAllBytes(PathOf(file));

    /// <summary>The file open for reading forwards, for a reader that takes a stream.</summary>
    public static FileStream Open(string file) =>
        new(PathOf(file), FileMode.Open, FileAccess.Read, FileShare.Read);
}
