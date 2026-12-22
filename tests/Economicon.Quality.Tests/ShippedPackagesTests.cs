// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a modder installs: the mod SDK and the engine assemblies a mod compiles against, each a package of
/// the engine's own version, under the engine's licence, holding its own build output and nothing from the
/// machine that built it (work/m6-mod-sdk/goal.md, *Done when*). Every other project of the solution - the
/// command line tool, the samples, the benchmarks, the tests - stays out.
/// </summary>
/// <remarks>
/// The pack runs on a copy of the worktree, not in it: the determinism analyzer is the one project whose
/// output the shared settings pin to the checkout's own artifacts folder, whatever else a build redirects, so
/// packing here would rewrite the analyzer other fixtures are compiling against. One pack serves every case.
/// </remarks>
[Category("Slow")]
public class ShippedPackagesTests
{
    /// <summary>The package a mod's project installs to get the engine and the rules it is built under.</summary>
    private const string ModSdk = "Economicon.ModSdk";

    /// <summary>The engine assemblies a mod compiles against (design doc, section 12).</summary>
    private static readonly string[] EngineAssemblies =
        ["Economicon.Content", "Economicon.Core", "Economicon.Sim"];

    private static readonly string[] Shipped = [.. EngineAssemblies, ModSdk];

    // Packing the solution builds all of it from cold in the copy: about two minutes on the owner's PC, so
    // ten means something is stuck.
    private static readonly TimeSpan PackTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));

    // What NuGet puts in every package itself: the content types, the relationships, and the metadata.
    private static readonly string[] Plumbing = ["_rels/", "package/", "[Content_Types].xml"];

    private RepoCopy _copy = null!;
    private Dictionary<string, string> _packages = null!;
    private string[] _machineFolders = null!;

    [OneTimeSetUp]
    public async Task PackTheSolutionAsync()
    {
        _copy = await RepoCopy.CreateAsync();
        var output = Path.Combine(_copy.Root, "packages");
        var pack = await Command.RunAsync(
            _copy.Root,
            PackTimeout,
            "dotnet",
            "pack",
            _copy.PathOf("Economicon.slnx"),
            "--nologo",
            "--configuration",
            ConfigurationTheseTestsWereBuiltIn,
            "--output",
            output);

        Assert.That(pack.ExitCode, Is.Zero, pack.Output);
        _packages = Directory
            .EnumerateFiles(output, "*.nupkg")
            .ToDictionary(package => Metadata(package, "id"), package => package, StringComparer.Ordinal);

        // Where the build ran, where everything of this user's is, and the checkout the tests came from: a
        // path out of any of them is a path a package carries off this machine.
        _machineFolders =
        [
            .. new[]
            {
                _copy.Root,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Worktree.Root,
            }.SelectMany(folder => new[] { folder, folder.Replace('\\', '/') }),
        ];
    }

    [OneTimeTearDown]
    public void RemoveTheCopy() => _copy.Dispose();

    [Test]
    public void PackOfTheSolution_ProducesTheModSdkAndTheAssembliesAModCompilesAgainst_AndNothingElse()
    {
        Assert.That(_packages.Keys, Is.EquivalentTo(Shipped));
    }

    [TestCaseSource(nameof(Shipped))]
    public void ShippedPackage_CarriesTheVersionTheSettingsFileDeclares(string id)
    {
        Assert.That(Metadata(PathOf(id), "version"), Is.EqualTo(ShippedPackageSettings.Version));
    }

    [TestCaseSource(nameof(Shipped))]
    public void ShippedPackage_IsUnderTheEnginesLicence(string id)
    {
        Assert.That(Metadata(PathOf(id), "license"), Is.EqualTo("AGPL-3.0-only"));
    }

    [TestCaseSource(nameof(Shipped))]
    public void ShippedPackage_SaysWhatItIsFor(string id)
    {
        // What the SDK leaves in a package that never set one, and what nuget.org shows under its name.
        Assert.That(Metadata(PathOf(id), "description"), Is.Not.EqualTo("Package Description"));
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
    public void ModSdkPackage_CarriesNoAssemblyOfItsOwn()
    {
        // A mod's output holds the engine it compiled against and no empty assembly beside it (T6).
        Assert.That(Contents(ModSdk), Is.Empty);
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
        _packages.TryGetValue(id, out var package)
            ? package
            : throw new InvalidOperationException(
                $"The pack produced no {id}, only {string.Join(", ", _packages.Keys.Order(StringComparer.Ordinal))}.");

    private static byte[] Content(ZipArchiveEntry entry)
    {
        using var content = entry.Open();
        using var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>What a package's own metadata says under <paramref name="field"/>.</summary>
    private static string Metadata(string package, string field)
    {
        using var archive = ZipFile.OpenRead(package);
        var nuspec = archive.Entries.Single(entry => entry.FullName.EndsWith(".nuspec", StringComparison.Ordinal));
        using var content = nuspec.Open();
        return XDocument
            .Load(content)
            .Descendants()
            .Single(element => string.Equals(element.Name.LocalName, field, StringComparison.Ordinal))
            .Value;
    }

    // Debug while a developer iterates, Release in the full check: packing in the configuration the test host
    // was built in keeps a pack off work the gate's own build has already done.
    private static string ConfigurationTheseTestsWereBuiltIn =>
        new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
}
