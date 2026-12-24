// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Reports;

namespace Economicon.Cli;

/// <summary>One <c>econ report</c> command line, once it has been read and found to be one.</summary>
internal sealed record ReportOptions
{
    /// <summary>
    /// How many reports one page holds where the command line asks for no other size: every report a folder
    /// keeps, so the usual listing is the whole of it (<see cref="ReportsInTheFolder.HowManyAreKept"/>).
    /// </summary>
    public const int DefaultLimit = ReportsInTheFolder.HowManyAreKept;

    /// <summary>
    /// How many of a report's log records are printed where the command line asks for no other count. The
    /// log a report holds runs to thousands of records; this many is a page of the run's last moments, and
    /// the file itself is named beside them for a reader that wants the rest.
    /// </summary>
    public const int DefaultLogRecords = 20;

    public required ReportVerb Verb { get; init; }

    /// <summary>The id or folder of the report to read, and empty where the whole folder is being listed.</summary>
    public required string Target { get; init; }

    /// <summary>Where the reports are: the folder given, or the one this system keeps the engine's own in.</summary>
    public required string Reports { get; init; }

    public required bool Json { get; init; }

    public required int Limit { get; init; }

    public required int Skipped { get; init; }

    /// <summary>How many of the report's log records a read prints.</summary>
    public required int LogRecords { get; init; }

    /// <summary>The command line, or null when it is not one. Nothing is read from disk until it holds up.</summary>
    public static ReportOptions? Parse(string[] options)
    {
        if (options.Length == 0 || VerbOf(options[0]) is not { } verb)
        {
            return null;
        }

        var draft = new Draft(verb);
        var at = 1;
        while (at < options.Length)
        {
            if (!draft.Read(options, ref at))
            {
                return null;
            }
        }

        return draft.Whole();
    }

    private static ReportVerb? VerbOf(string verb) => verb switch
    {
        "list" => ReportVerb.List,
        "read" => ReportVerb.Read,
        _ => null,
    };

    /// <summary>
    /// A command line as far as it has been read. An option that is not one, or a value that is not the kind
    /// of thing the option takes, stops the reading rather than being passed over.
    /// </summary>
    private sealed class Draft(ReportVerb verb)
    {
        private string _target = string.Empty;
        private string _reports = string.Empty;
        private bool _json;
        private int _limit = DefaultLimit;
        private int _skipped;
        private int _logRecords = DefaultLogRecords;

        /// <summary>Reads the option or the report at <paramref name="at"/> and moves past it.</summary>
        public bool Read(string[] options, ref int at)
        {
            var option = options[at];
            if (!option.StartsWith("--", StringComparison.Ordinal))
            {
                at++;
                return SetTarget(option);
            }

            if (string.Equals(option, "--json", StringComparison.Ordinal))
            {
                _json = true;
                at++;
                return true;
            }

            if (at + 1 >= options.Length)
            {
                return false;
            }

            var value = options[at + 1];
            at += 2;
            return Set(option, value);
        }

        /// <summary>The whole command line, or null when what was read is not one.</summary>
        public ReportOptions? Whole() =>
            verb == ReportVerb.Read && _target.Length == 0
                ? null
                : new ReportOptions
                {
                    Verb = verb,
                    Target = _target,
                    Reports = _reports.Length == 0 ? ReportsFolder.Default(EngineInfo.Name) : _reports,
                    Json = _json,
                    Limit = _limit,
                    Skipped = _skipped,
                    LogRecords = _logRecords,
                };

        // Only read is given a report, and only one: a second word is a mistake in what was asked for and
        // not a second report, since a verb that reads one answers about one.
        private bool SetTarget(string value)
        {
            if (verb != ReportVerb.Read || value.Length == 0 || _target.Length > 0)
            {
                return false;
            }

            _target = value;
            return true;
        }

        private bool Set(string option, string value) => option switch
        {
            "--reports" => SetReports(value),
            "--limit" => SetLimit(value),
            "--skip" => SetSkipped(value),
            "--log-records" => SetLogRecords(value),
            _ => false,
        };

        private bool SetReports(string value)
        {
            if (value.Length == 0)
            {
                return false;
            }

            _reports = value;
            return true;
        }

        // A page of nothing is not a page: a limit says how much to show, so it is at least one. Only a
        // listing is paged, so a page beside a read is a mistake in what was asked for and not an option to
        // pass over - the read answers about the one report it was given.
        private bool SetLimit(string value)
        {
            if (verb != ReportVerb.List || Count(value) is not { } most || most < 1)
            {
                return false;
            }

            _limit = most;
            return true;
        }

        private bool SetSkipped(string value)
        {
            if (verb != ReportVerb.List || Count(value) is not { } over)
            {
                return false;
            }

            _skipped = over;
            return true;
        }

        // None at all is a count here: a reader that wants the manifest and the files, and none of the log.
        // A listing holds no log records, so this one goes the other way.
        private bool SetLogRecords(string value)
        {
            if (verb != ReportVerb.Read || Count(value) is not { } many)
            {
                return false;
            }

            _logRecords = many;
            return true;
        }

        private static int? Count(string text) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : null;
    }
}
