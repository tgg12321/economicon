// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Economicon.UI.Tests;

/// <summary>
/// The state fields one widget of a copied screen reports, written as <c>name=value</c> in the order its kind
/// wrote them, which is the order the screen's JSON carries them in. A reader of the copy, not of the tree.
/// </summary>
internal static class Fields
{
    internal static string Of(ScreenCopy copy, int widget)
    {
        var fields = new StringBuilder();
        for (var field = 0; field < copy.FieldCountOf(widget); field++)
        {
            var reported = copy.FieldOf(widget, field);
            fields.Append(field == 0 ? string.Empty : " ").Append(reported.Name).Append('=');
            switch (reported.Kind)
            {
                case ReportedFieldKind.Text:
                    fields.Append(reported.Text);
                    break;
                case ReportedFieldKind.Truth:
                    fields.Append(reported.Truth ? "true" : "false");
                    break;
                default:
                    fields.Append(reported.Whole.ToString(CultureInfo.InvariantCulture));
                    break;
            }
        }

        return fields.ToString();
    }
}
