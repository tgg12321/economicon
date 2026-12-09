// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Core.Tests;

/// <summary>
/// Sets the thread's culture for as long as it lives, so a test can show an answer does not depend on one.
/// The build runs with <c>InvariantGlobalization</c> on (quality/Economicon.props), so a named culture here is
/// a culture object with that name whose text rules are the invariant ones; the test project asks for
/// <c>PredefinedCulturesOnly=false</c> so that such an object can be made at all. What that costs, and what
/// still proves the order is ordinal, is in work/m1-rng-ids/questions.md (A6).
/// </summary>
internal sealed class WhileTheCultureIs : IDisposable
{
    /// <summary>The name that asks for the invariant culture itself.</summary>
    public const string Invariant = "";

    private readonly CultureInfo _was = CultureInfo.CurrentCulture;

    public WhileTheCultureIs(string name) =>
        CultureInfo.CurrentCulture = name.Length == 0 ? CultureInfo.InvariantCulture : new CultureInfo(name);

    public WhileTheCultureIs(CultureInfo culture) => CultureInfo.CurrentCulture = culture;

    /// <summary>
    /// A culture whose numbers read nothing like the invariant one's. Under <c>InvariantGlobalization</c>
    /// every named culture formats as the invariant one does (work/m1-rng-ids/questions.md, A6), so a test
    /// that has to show a value is formatted invariantly - and not merely that two invariant formatters
    /// agree - needs a culture whose separators and signs really differ. These are the ones a formatter
    /// reading the current culture would use.
    /// </summary>
    public static CultureInfo WhereNumbersReadDifferently()
    {
        var culture = new CultureInfo("de-DE");
        culture.NumberFormat.NumberDecimalSeparator = ",";
        culture.NumberFormat.NegativeSign = "!";
        culture.NumberFormat.PositiveSign = "^";

        return culture;
    }

    public void Dispose() => CultureInfo.CurrentCulture = _was;
}
