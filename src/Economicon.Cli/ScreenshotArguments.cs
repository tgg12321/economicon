// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>What a client may say with <c>world:screenshot</c> (<see cref="ServedMethods.Screenshot"/>).</summary>
internal static class ScreenshotArguments
{
    /// <summary>Which view <c>world:screenshot</c> pictures on its own.</summary>
    public static readonly ConsoleArgument ViewToPicture = new(
        "view",
        ConsoleArgumentKind.Text,
        "Which open view to draw on its own, as 'pack:name'; left out, the picture is of the window as it "
            + "stands and no frame is drawn for it.",
        Optional: true);

    /// <summary>How wide that view's picture is.</summary>
    public static readonly ConsoleArgument PictureWidth = new(
        "width",
        ConsoleArgumentKind.WholeNumber,
        "How wide the view's picture is in pixels, up to the renderer's limit on a side; needed with 'view' "
            + "and refused without it.",
        Optional: true);

    /// <summary>How tall that view's picture is.</summary>
    public static readonly ConsoleArgument PictureHeight = new(
        "height",
        ConsoleArgumentKind.WholeNumber,
        "How tall the view's picture is in pixels, up to the renderer's limit on a side; needed with 'view' "
            + "and refused without it.",
        Optional: true);

    /// <summary>Which bound action the pictured frame answers a press of.</summary>
    public static readonly ConsoleArgument ActionToPress = new(
        "press",
        ConsoleArgumentKind.Text,
        "Which bound action, as 'pack:name', to press the key of on the frame the picture is taken from, so "
            + "a picture can be of a run answering an input; left out, nothing is pressed. A game host alone "
            + "answers this: a served world has no window and no input to press.",
        Optional: true);
}
