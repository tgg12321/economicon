// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The one pack committed in this repo that carries code, named in one place: the tests of the pack itself
/// (<see cref="CommittedCodePackTests"/>) and of the line CI compares it under
/// (<see cref="SampleFingerprintsTests"/>) hold it to the same folder, file and hash.
/// </summary>
internal static class CommittedCodePack
{
    /// <summary>The pack folder as it lies in the repo, which is what a host would be handed.</summary>
    public static string Folder { get; } =
        Path.Combine(Worktree.Root, "testmods", "packs", "testpack-rebuilt-code");

    public const string Id = "testrebuilt";

    /// <summary>The module its assembly declares, which no catalog of the engine's own has.</summary>
    public const string ModulesId = "testrebuilt:count";

    public const string AssemblyPath = "code/TestMod.Rebuilt.dll";

    /// <summary>
    /// The hash of the bytes committed, and the reason they are committed rather than built: this number is
    /// the same on every machine because the file is. A fixture rebuilt and committed again is a different
    /// file and fails here first, before three machines are compared over it.
    /// </summary>
    public const ulong Hash = 0xB5AE85EE3F186417;

    /// <summary>The hash as every message about a code fingerprint writes it.</summary>
    public static string HashAsPrinted { get; } = FormattableString.Invariant($"0x{Hash:X16}");
}
