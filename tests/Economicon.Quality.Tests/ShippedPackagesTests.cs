// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Text;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a modder installs: the mod SDK and the engine assemblies a mod compiles against, each a package of
/// the engine's own version, under the engine's licence, holding its own build output and nothing from the
/// machine that built it (work/m6-mod-sdk/goal.md, *Done when*). Every other project of the solution - the
/// command line tool, the samples, the benchmarks, the tests - stays out.
/// </summary>
[Category("Slow")]
public class ShippedPackagesTests
{
    /// <summary>The package a mod's project installs to get the engine and the rules it is built under.</summary>
    private const string ModSdk = "Economicon.ModSdk";

    /// <summary>The engine assemblies a mod compiles against (design doc, section 12).</summary>
    private static readonly string[] EngineAssemblies =
    [
        "Economicon.Content", "Economicon.Core", "Economicon.Sim",
        // The presentation half, which a mod that brings screens of its own compiles against: the loader
        // carries the contract for a pack's screens and the three below it carry the types that contract
        // and a mod's own screens name (work/m7-idle-mods/progress.md, T8).
        "Economicon.Audio", "Economicon.Mods", "Economicon.Platform", "Economicon.Render", "Economicon.UI",
    ];

    private static readonly string[] Shipped = [.. EngineAssemblies, ModSdk];

    /// <summary>
    /// What the mod SDK package carries: what a mod's build imports, the lists it reads, and the determinism
    /// rules the compiler loads.
    /// </summary>
    private static readonly string[] TheRulesAModIsHeldTo =
    [
        "analyzers/dotnet/cs/Economicon.Analyzers.dll",
        "build/BannedSymbols.Sim.txt",
        "build/BannedSymbols.txt",
        "build/Economicon.ModSdk.targets",
    ];

    /// <summary>
    /// Each file the package carries that the engine's own build reads or produces, as the package entry and
    /// the path it is taken from. One source: a mod and the engine can never be held to different rules
    /// (work/m6-mod-sdk/goal.md, *Done when*).
    /// </summary>
    private static readonly (string Entry, string File)[] TakenFromTheEnginesOwnBuild =
    [
        ("analyzers/dotnet/cs/Economicon.Analyzers.dll", "artifacts/Economicon.Analyzers.dll"),
        ("build/BannedSymbols.Sim.txt", "quality/BannedSymbols.Sim.txt"),
        ("build/BannedSymbols.txt", "quality/BannedSymbols.txt"),
    ];

    // What NuGet puts in every package itself: the content types, the relationships, and the metadata.
    private static readonly string[] Plumbing = ["_rels/", "package/", "[Content_Types].xml"];

    private PackedFeed _feed = null!;
    private string[] _machineFolders = null!;

    [OneTimeSetUp]
    public async Task ReadThePackAsync()
    {
        _feed = await PackedFeed.OfThisCheckoutAsync();

        // Where the pack ran, where everything of this user's is, and the checkout the tests came from: a
        // path out of any of them is a path a package carries off this machine.
        _machineFolders =
        [
            .. new[]
            {
                _feed.PackedIn,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Worktree.Root,
            }.SelectMany(folder => new[] { folder, folder.Replace('\\', '/') }),
        ];
    }

    [Test]
    public void PackOfTheSolution_ProducesTheModSdkAndTheAssembliesAModCompilesAgainst_AndNothingElse()
    {
        Assert.That(_feed.Packages.Keys, Is.EquivalentTo(Shipped));
    }

    [TestCaseSource(nameof(Shipped))]
    public void ShippedPackage_CarriesTheVersionTheSettingsFileDeclares(string id)
    {
        Assert.That(PackedFeed.Metadata(PathOf(id), "version"), Is.EqualTo(ShippedPackageSettings.Version));
    }

    [TestCaseSource(nameof(Shipped))]
    public void ShippedPackage_IsUnderTheEnginesLicence(string id)
    {
        Assert.That(PackedFeed.Metadata(PathOf(id), "license"), Is.EqualTo("AGPL-3.0-only"));
    }

    [TestCaseSource(nameof(Shipped))]
    public void ShippedPackage_SaysWhatItIsFor(string id)
    {
        // What the SDK leaves in a package that never set one, and what nuget.org shows under its name.
        Assert.That(PackedFeed.Metadata(PathOf(id), "description"), Is.Not.EqualTo("Package Description"));
    }

    [TestCaseSource(nameof(Shipped))]
    public void ShippedPackage_HoldsNoPathFromTheMachineThatBuiltIt(string id)
    {
        var naming = EntriesNamingTheBuildMachine(id);

        Assert.That(
            naming,
            Is.Empty,
            $"{id} carries the path of the machine that built it, in {string.Join(", ", naming)}.");
    }

    [TestCaseSource(nameof(EngineAssemblies))]
    public void EnginePackage_HoldsItsOwnAssemblyAndDocumentation_AndNoOtherFile(string id)
    {
        Assert.That(
            Contents(id),
            Is.EqualTo(new[] { $"lib/net10.0/{id}.dll", $"lib/net10.0/{id}.xml" }));
    }

    [Test]
    public void ModSdkPackage_CarriesTheRulesAModIsHeldTo_AndNoAssemblyOfItsOwn()
    {
        // Nothing under lib/: a mod's output holds the engine it compiled against and no empty assembly
        // beside it (T6). What the package does carry is what a mod's build imports and the lists it reads.
        Assert.That(Contents(ModSdk), Is.EqualTo(TheRulesAModIsHeldTo));
    }

    [TestCaseSource(nameof(TakenFromTheEnginesOwnBuild))]
    public void ModSdkPackage_CarriesTheVeryFileTheEnginesOwnBuildUses((string Entry, string File) taken)
    {
        // Byte for byte against the checkout the pack ran in: the two lists as the engine's own projects
        // read them, and the analyzer assembly as the engine's own compilations loaded it. A copy of either
        // kept in the package project would drift from the engine, and this is what fails when it does.
        using var package = ZipFile.OpenRead(PathOf(ModSdk));
        var entry = package.Entries.SingleOrDefault(
            file => string.Equals(file.FullName, taken.Entry, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"{ModSdk} carries no {taken.Entry}.");

        Assert.That(
            Content(entry),
            Is.EqualTo(File.ReadAllBytes(Path.Combine(_feed.PackedIn, taken.File))),
            $"{taken.Entry} is not the {taken.File} the engine builds with.");
    }

    /// <summary>The files a package holds of its own, the plumbing NuGet adds left out, in path order.</summary>
    private IReadOnlyList<string> Contents(string id)
    {
        using var package = ZipFile.OpenRead(PathOf(id));
        return [.. package.Entries
            .Select(entry => entry.FullName)
            .Where(entry => !entry.EndsWith(".nuspec", StringComparison.Ordinal)
                && !Plumbing.Any(part => entry.StartsWith(part, StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal)];
    }

    private IReadOnlyList<string> EntriesNamingTheBuildMachine(string id)
    {
        using var package = ZipFile.OpenRead(PathOf(id));
        return [.. package.Entries
            .Where(entry => NamesTheBuildMachine(Content(entry)))
            .Select(entry => entry.FullName)
            .Order(StringComparer.Ordinal)];
    }

    private bool NamesTheBuildMachine(byte[] content) =>
        _machineFolders.Any(folder =>
            Encoding.Latin1.GetString(content).Contains(folder, StringComparison.OrdinalIgnoreCase)
            || Encoding.Unicode.GetString(content).Contains(folder, StringComparison.OrdinalIgnoreCase));

    private string PathOf(string id) =>
        _feed.Packages.TryGetValue(id, out var package)
            ? package
            : throw new InvalidOperationException(
                $"The pack produced no {id}, only {string.Join(", ", _feed.Packages.Keys.Order(StringComparer.Ordinal))}.");

    private static byte[] Content(ZipArchiveEntry entry)
    {
        using var content = entry.Open();
        using var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy.ToArray();
    }
}
