// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> over a pack that describes a screen: the layout is read through the same def
/// loader and the same position-carrying reader as every other def, so a screen of one container and one text
/// widget passes and a widget of a kind nothing registered is reported with its pack, file and line
/// (goal.md of work/m5-layout-files, <i>Visible</i>).
/// </summary>
public class ContentValidateScreenTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int Ok = 0;

    private const int ContentFaults = 1;

    private const string Screens = "defs/screens.json";

    private const string Pack = "screens";

    [Test]
    public void ContentValidate_APackOfAColumnAndAText_ExitsOkAndNamesNoFault()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:screen", "id": "screens:main" },
              { "type": "engine:widget", "id": "screens:body", "screen": "screens:main", "kind": "engine:column" },
              { "type": "engine:widget", "id": "screens:greeting", "screen": "screens:main",
                "kind": "engine:text", "holder": "screens:body", "text": "Trade" }
            ]
            """);

        var (exitCode, _, error) = Validate(packs);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
    }

    [Test]
    public void ContentValidate_AWidgetOfAKindNothingRegistered_ReportsThePackTheFileAndTheLine()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:screen", "id": "screens:main" },
              { "type": "engine:widget", "id": "screens:body", "screen": "screens:main", "kind": "screens:nothing" }
            ]
            """);

        var (exitCode, output, _) = Validate(packs);

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("screens:nothing"));
            Assert.That(output, Does.Contain(Screens));
            Assert.That(output, Does.Contain("\"line\":3"));
        });
    }

    private static string[] OnePack(PackFolder folder, string defs) =>
        [folder.Pack(Pack, PackFolder.Manifest(Pack), (Screens, defs))];

    /// <summary>
    /// Runs the verb over a pack set with the catalog <c>econ</c> itself runs with, so the screen def types
    /// reach it the way they reach the binary, and writes what it wrote into the test's own output
    /// (.claude/rules/visibility.md).
    /// </summary>
    private static (int ExitCode, string Output, string Error) Validate(string[] packs)
    {
        string[] arguments = ["content", "validate", .. packs, "--json"];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
