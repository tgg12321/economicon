// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// The half of the text and number field kinds that reads what a layout file wrote for one of their widgets:
/// the range a number field is read against, the faults a file that wrote none or wrote two leaves behind,
/// and the state a widget of either kind is built with. Nothing here runs on a frame.
/// </summary>
internal sealed partial class TextFieldType
{
    protected internal override void ReportWhatItCannotUse(WrittenWidget written)
    {
        var range = written.Written;
        if (!ReadsANumber)
        {
            ReportARangeWrittenOnATextField(written, range);
            return;
        }

        switch (range)
        {
            case { WholeRange: null, StepRange: null }:
                written.Report(
                    WholeRangeField,
                    ContentErrorKind.MissingField,
                    $"A number field is read as one of the engine's two exact numbers, so it is written with "
                        + $"a '{WholeRangeField}' or a '{StepRangeField}' and nothing else says which.");
                break;
            case { WholeRange: not null, StepRange: not null }:
                written.Report(
                    StepRangeField,
                    ContentErrorKind.FieldTheWidgetKindHasNot,
                    $"A number field is read as whole numbers or as steps, not as both, so it is written with "
                        + $"a '{WholeRangeField}' or a '{StepRangeField}' and not with each.");
                break;
            case { WholeRange: { } whole } when whole.Highest < whole.Lowest:
                ReportABackwardsRange(written, WholeRangeField, whole.Lowest, whole.Highest);
                break;
            case { StepRange: { } steps } when steps.Highest < steps.Lowest:
                ReportABackwardsRange(written, StepRangeField, steps.Lowest.Raw, steps.Highest.Raw);
                break;
            default:
                break;
        }
    }

    protected internal override bool StateReadsTheViewModel => false;

    protected internal override object StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(written);
        var on = written.TurnedOff is not { Truth: true };
        return ReadsANumber
            ? new NumberFieldWidget(face, pixelSize, TheRange(written)) { Enabled = on }
            : new TextFieldWidget(face, pixelSize) { Enabled = on };
    }

    protected internal override bool CanBeTurnedOff => true;

    // Which of the two kinds this instance was registered as, which is the only thing that differs between
    // them: a number field is a text field whose state reads its text as a number.
    private bool ReadsANumber => Id == WidgetTree.NumberField;

    private static NumberRange TheRange(WidgetDef written) =>
        written.StepRange is { } steps
            ? NumberRange.OfSteps(steps.Lowest, steps.Highest)
            : NumberRange.OfWholeNumbers(written.WholeRange!.Lowest, written.WholeRange.Highest);

    private static void ReportARangeWrittenOnATextField(WrittenWidget written, WidgetDef range)
    {
        if (range.WholeRange is null && range.StepRange is null)
        {
            return;
        }

        var field = range.WholeRange is null ? StepRangeField : WholeRangeField;
        written.Report(
            field,
            ContentErrorKind.FieldTheWidgetKindHasNot,
            $"A text field holds characters and reads no number out of them, so it is written with no "
                + $"'{field}'. A field read as a number is of kind '{WidgetTree.NumberField}'.");
    }

    private static void ReportABackwardsRange(
        WrittenWidget written, string field, long lowest, long highest) =>
        written.Report(
            field,
            ContentErrorKind.FieldOutOfRange,
            string.Format(
                CultureInfo.InvariantCulture,
                "A number field accepts the numbers from its lowest to its highest, and this '{0}' has a "
                    + "highest of {1} under a lowest of {2}.",
                field,
                highest,
                lowest));
}
