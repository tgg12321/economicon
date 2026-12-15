// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>One <c>econ call</c> command line, once it has been read and found to be one.</summary>
internal sealed record CallOptions
{
    /// <summary>The method to ask for, or empty when the command line named none and asks for the list.</summary>
    public required string Method { get; init; }

    public required bool Json { get; init; }

    /// <summary>The run folder to call, or null to call the newest world being served.</summary>
    public required string? Run { get; init; }

    /// <summary>Where run folders are looked for.</summary>
    public required string RunsFolder { get; init; }

    /// <summary>The command line, or null when it is not one.</summary>
    public static CallOptions? Parse(string[] options)
    {
        var draft = new Draft();
        var at = 0;
        while (at < options.Length)
        {
            if (!draft.Read(options, ref at))
            {
                return null;
            }
        }

        return draft.Whole();
    }

    /// <summary>
    /// A command line as far as it has been read. An option that is not one, or one with no value after it,
    /// stops the reading rather than being passed over.
    /// </summary>
    private sealed class Draft
    {
        private string _method = string.Empty;
        private bool _json;
        private string? _run;
        private string _runsFolder = Program.DefaultRunsFolder;

        /// <summary>Reads the option or the method at <paramref name="at"/> and moves past it.</summary>
        public bool Read(string[] options, ref int at)
        {
            var option = options[at];
            if (!option.StartsWith("--", StringComparison.Ordinal))
            {
                // One method a call, as a request carries one: a second bare word is a mistake, not a
                // second question.
                if (_method.Length > 0)
                {
                    return false;
                }

                _method = option;
                at++;
                return true;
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

        /// <summary>The whole command line that was read.</summary>
        public CallOptions Whole() =>
            new() { Method = _method, Json = _json, Run = _run, RunsFolder = _runsFolder };

        private bool Set(string option, string value)
        {
            switch (option)
            {
                case "--run":
                    _run = value;
                    return true;
                case "--runs":
                    _runsFolder = value;
                    return true;
                default:
                    return false;
            }
        }
    }
}
