// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text.Json;

namespace Economicon.UI.Tests;

/// <summary>
/// One answer read back: what it says about the frame it was taken at and whether every widget in it belongs
/// to that one frame. Read without allocating, because a run watches a thousand answers and a reader that
/// allocated per answer would have the collector running through the run it is watching.
/// </summary>
/// <param name="Frame">The frame the answer says it was taken at.</param>
/// <param name="Total">How many widgets the screen held that frame.</param>
/// <param name="Widgets">How many widgets the answer holds.</param>
/// <param name="RootChildCount">How many children the root claimed.</param>
/// <param name="Height">The height of the first button, which names the frame that laid it out.</param>
/// <param name="HeightsAgree">Whether every button was laid out at that same height.</param>
/// <param name="WidgetsOutOfPlace">
/// Widgets whose parent or child count is not what this screen's shape allows: a button that is not the
/// root's child, a button with children of its own, or a root something else holds.
/// </param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct AnswerRead(
    long Frame,
    int Total,
    int Widgets,
    int RootChildCount,
    int Height,
    bool HeightsAgree,
    int WidgetsOutOfPlace)
{
    /// <summary>Reads one answer of <see cref="ScreenCopyJson"/> back, as the agent that asked for it would.</summary>
    internal static AnswerRead Of(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        var read = Reading.Nothing;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.PropertyName)
            {
                Take(ref reader, ref read);
            }
        }

        return new AnswerRead(
            read.Frame,
            read.Total,
            read.Widgets,
            read.RootChildren,
            read.Height,
            read.HeightsAgree,
            read.OutOfPlace);
    }

    // The screen's own total comes before the first widget, and none of these widgets has rows, so the first
    // "frame" and the first "total" are the answer's own and not a widget's page of rows.
    private static void Take(ref Utf8JsonReader reader, ref Reading read)
    {
        if (read.Frame < 0 && reader.ValueTextEquals("frame"))
        {
            read.Frame = Next(ref reader).GetInt64();
        }
        else if (read.Total < 0 && reader.ValueTextEquals("total"))
        {
            read.Total = Next(ref reader).GetInt32();
        }
        else if (reader.ValueTextEquals("widget"))
        {
            read.Widget = Next(ref reader).GetInt32();
            read.Widgets++;
            read.BoundsAreNext = true;
        }
        else
        {
            TakeOfTheWidget(ref reader, ref read);
        }
    }

    private static void TakeOfTheWidget(ref Utf8JsonReader reader, ref Reading read)
    {
        if (reader.ValueTextEquals("parent"))
        {
            read.OutOfPlace += IsOutOfPlace(read.Widget, parent: Next(ref reader).GetInt32()) ? 1 : 0;
        }
        else if (reader.ValueTextEquals("childCount"))
        {
            var children = Next(ref reader).GetInt32();
            if (read.Widget == RebuiltScreen.Root)
            {
                read.RootChildren = children;
            }
            else
            {
                read.OutOfPlace += children == 0 ? 0 : 1;
            }
        }
        else if (read.BoundsAreNext && reader.ValueTextEquals("height"))
        {
            // A widget's own bounds come before the pixels it was laid out in, so this is the first height of
            // each widget's entry and the one in logical units. The root's own height is the screen's and says
            // nothing about the frame; the buttons it holds are the ones a frame gives a height of its own.
            read.BoundsAreNext = false;
            if (read.Widget == RebuiltScreen.Root)
            {
                return;
            }

            var laidOutAt = Next(ref reader).GetInt32();
            read.HeightsAgree &= read.Height < 0 || laidOutAt == read.Height;
            read.Height = read.Height < 0 ? laidOutAt : read.Height;
        }
    }

    private static bool IsOutOfPlace(int widget, int parent) =>
        widget == RebuiltScreen.Root ? parent != WidgetTree.NoWidget : parent != RebuiltScreen.Root;

    private static ref Utf8JsonReader Next(ref Utf8JsonReader reader)
    {
        reader.Read();
        return ref reader;
    }

    // What has been read so far, carried by reference through the walk.
    [StructLayout(LayoutKind.Auto)]
    private struct Reading
    {
        public long Frame;
        public int Total;
        public int Widgets;
        public int Widget;
        public int RootChildren;
        public int Height;
        public int OutOfPlace;
        public bool HeightsAgree;
        public bool BoundsAreNext;

        // Nothing read yet: every number the walk fills in is below zero until the answer gives it, so a field
        // the JSON never carried cannot pass for a field it carried as 0.
        public static Reading Nothing => new()
        {
            Frame = -1,
            Total = -1,
            Widget = -1,
            RootChildren = -1,
            Height = -1,
            HeightsAgree = true,
        };
    }
}
