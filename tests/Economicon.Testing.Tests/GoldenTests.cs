// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Testing.Tests;

// A golden file is what freezes a byte format: the check must fail on any difference, say where, and leave
// what it got beside the file so the difference can be looked at. It must never write the golden file itself.
public class GoldenTests
{
    private string _folder = "";

    // Golden.Verify looks beside the test's source file; these tests hand it a source file in a folder of
    // their own.
    private string TestFile => Path.Combine(_folder, "SomeTests.cs");

    private string VerifiedFile => Path.Combine(_folder, "Sample.verified.txt");

    private string ReceivedFile => Path.Combine(_folder, "Sample.received.txt");

    [SetUp]
    public void MakeFolder() =>
        _folder = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-golden-tests", Guid.NewGuid().ToString("N"))).FullName;

    [TearDown]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Verify_TextEqualToTheGoldenFile_Passes()
    {
        File.WriteAllText(VerifiedFile, "one\ntwo\n");

        Assert.That(() => Golden.Verify("one\ntwo\n", "Sample", TestFile), Throws.Nothing);
    }

    [Test]
    public void Verify_TextThatDiffers_FailsNamingTheFirstLineThatDiffersAndBothTexts()
    {
        File.WriteAllText(VerifiedFile, "one\ntwo\nthree\n");

        Assert.That(
            () => Golden.Verify("one\nTWO\nTHREE\n", "Sample", TestFile),
            Throws.TypeOf<AssertionException>().With.Message.Contain("Sample.verified.txt")
                .And.Message.Contain("Line 2")
                .And.Message.Contain("'two'")
                .And.Message.Contain("'TWO'"));
    }

    [Test]
    public void Verify_TextThatIsTheGoldenFileAndMore_FailsNamingTheFirstLineTheFileLacks()
    {
        File.WriteAllText(VerifiedFile, "one\n");

        Assert.That(
            () => Golden.Verify("one\ntwo\n", "Sample", TestFile),
            Throws.TypeOf<AssertionException>().With.Message.Contain("Line 2").And.Message.Contain("'two'"));
    }

    [Test]
    public void Verify_TextThatDiffers_LeavesWhatItGotBesideTheGoldenFileAndTheGoldenFileAsItWas()
    {
        File.WriteAllText(VerifiedFile, "one\n");

        Assert.That(() => Golden.Verify("uno\n", "Sample", TestFile), Throws.TypeOf<AssertionException>());

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(ReceivedFile), Is.EqualTo("uno\n"));
            Assert.That(File.ReadAllText(VerifiedFile), Is.EqualTo("one\n"));
        });
    }

    // A check that wrote the golden file when it was missing would pass on whatever the code did that day.
    [Test]
    public void Verify_NoGoldenFile_FailsNamingTheFileAndDoesNotWriteIt()
    {
        Assert.That(
            () => Golden.Verify("one\n", "Sample", TestFile),
            Throws.TypeOf<AssertionException>().With.Message.Contain("Sample.verified.txt"));

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(VerifiedFile), Is.False);
            Assert.That(File.ReadAllText(ReceivedFile), Is.EqualTo("one\n"));
        });
    }
}
