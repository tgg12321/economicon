// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Xml.Linq;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The split the mod SDK keeps: the engine's own build judges how its code is written, and a mod's build
/// judges only whether it reaches the same result on every machine (work/m6-mod-sdk/goal.md, *Done when*).
/// Every part of the house style is asserted from both sides here, so neither half can drift in silence.
/// </summary>
[Category("Slow")]
public class HouseStyleStaysOutOfAModsBuildTests
{
    /// <summary>The package a mod's project installs, and the file its build imports from it.</summary>
    private const string ModSdk = "Economicon.ModSdk";
    private const string TheImport = "build/Economicon.ModSdk.targets";
    private const string Metadata = ".nuspec";

    /// <summary>
    /// What the engine's house style is made of, each as the name it is written under in
    /// <c>quality/Economicon.props</c>: the three settings that make style a build error, the two analyzer
    /// packages that judge style, the file that sets the metric limits, and the severities every engine
    /// project is held to. None of them says anything about determinism.
    /// </summary>
    private static readonly string[] TheEnginesHouseStyle =
    [
        "TreatWarningsAsErrors",
        "EnforceCodeStyleInBuild",
        "GenerateDocumentationFile",
        "Meziantou.Analyzer",
        "Roslynator.Analyzers",
        "CodeMetricsConfig.txt",
        "Economicon.globalconfig",
    ];

    /// <summary>
    /// Everything the SDK package installs into a mod's build: the engine from the top of each of its two
    /// halves - Economicon.Sim for the simulation and Economicon.Mods, which carries the contract for the
    /// screens a pack brings and reaches the interface library, for the presentation - and the one analyzer
    /// the banned-call lists are read by. A house-style analyzer arriving as a dependency fails this.
    /// </summary>
    private static readonly string[] WhatTheSdkInstallsInAMod =
        ["Economicon.Mods", "Economicon.Sim", "Microsoft.CodeAnalysis.BannedApiAnalyzers"];

    private string[] _theEnginesOwnBuild = null!;
    private string[] _whatAModsBuildIsHanded = null!;
    private string[] _whatTheSdkDependsOn = null!;

    [OneTimeSetUp]
    public async Task ReadBothSidesOfTheSplitAsync()
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();
        var package = feed.Packages[ModSdk];

        _theEnginesOwnBuild =
            [.. NamesIn(XDocument.Load(Path.Combine(Worktree.Root, "quality", "Economicon.props")))];
        _whatAModsBuildIsHanded = [.. NamesIn(Entry(package, TheImport))];
        _whatTheSdkDependsOn =
        [
            .. Entry(package, Metadata)
                .Descendants()
                .Where(element => string.Equals(element.Name.LocalName, "dependency", StringComparison.Ordinal))
                .Select(element => element.Attribute("id")!.Value)
                .Order(StringComparer.Ordinal),
        ];
    }

    [TestCaseSource(nameof(TheEnginesHouseStyle))]
    public void EnginesOwnBuild_IsHeldToItsHouseStyle(string name)
    {
        // The other half of each case below: a part of the house style that quietly left the engine's own
        // settings would make "it does not travel to a mod" true for the wrong reason.
        Assert.That(
            _theEnginesOwnBuild,
            Has.Some.Contains(name),
            $"quality/Economicon.props no longer holds the engine's own code to {name}.");
    }

    [TestCaseSource(nameof(TheEnginesHouseStyle))]
    public void ModsBuild_IsHandedNoneOfTheEnginesHouseStyle(string name)
    {
        // Read from the package a modder installs, not from the file in the checkout, and from its elements
        // and their attributes, so a comment naming a setting is not mistaken for setting it.
        Assert.That(
            _whatAModsBuildIsHanded,
            Has.None.Contains(name),
            $"{TheImport} hands a mod's build {name}, which is the engine's house style.");
    }

    [Test]
    public void ModSdkPackage_InstallsTheEngineAndTheBannedCallAnalyzer_AndNothingElse()
    {
        // A package reference is the other way house style could reach a mod: a style analyzer named here,
        // or left to flow out of an engine package, would judge a modder's code without the SDK saying so.
        Assert.That(_whatTheSdkDependsOn, Is.EqualTo(WhatTheSdkInstallsInAMod));
    }

    /// <summary>
    /// Every name a build file mentions as a setting, an item or an attribute: element names and attribute
    /// values, which leaves out the comments. A comment may name a setting precisely to say it is not set.
    /// </summary>
    private static IEnumerable<string> NamesIn(XDocument build) =>
        build
            .Descendants()
            .SelectMany(element => element
                .Attributes()
                .Select(attribute => attribute.Value)
                .Append(element.Name.LocalName));

    /// <summary>One file of the package, as XML: the build file it imports, or its own metadata.</summary>
    private static XDocument Entry(string package, string name)
    {
        using var archive = ZipFile.OpenRead(package);
        using var content = archive
            .Entries
            .Single(entry => entry.FullName.EndsWith(name, StringComparison.Ordinal))
            .Open();

        return XDocument.Load(content);
    }
}
