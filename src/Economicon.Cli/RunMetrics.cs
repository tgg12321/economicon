// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a run's metric series came to: for every series its sampler holds, the value of its last sample and
/// the least and greatest it was sampled at, read off the latest tick's sample as each tick closes. Three
/// numbers a series and not the samples themselves, so a run of a million ticks costs the memory of a run of
/// ten (progress.md, T2); the samples of the latest tick stay the sampler's own.
/// </summary>
internal sealed class RunMetrics
{
    private readonly MetricSampler _sampler;
    private readonly int[] _inNameOrder;
    private readonly MetricRange[] _ranges;
    private bool _wereSampled;

    private RunMetrics(MetricSampler sampler, int[] inNameOrder, MetricRange[] ranges)
    {
        _sampler = sampler;
        _inNameOrder = inNameOrder;
        _ranges = ranges;
    }

    /// <summary>The series <paramref name="sampler"/> holds, in the order a report writes them.</summary>
    public static RunMetrics Over(MetricSampler sampler)
    {
        ArgumentNullException.ThrowIfNull(sampler);

        return new RunMetrics(sampler, InNameOrder(sampler), new MetricRange[sampler.SeriesCount]);
    }

    /// <summary>
    /// Every series, in the ordinal order of their names, each with the name it was registered under and
    /// what it came to over the run.
    /// </summary>
    public IEnumerable<(string Name, MetricRange Range)> InReportOrder()
    {
        foreach (var series in _inNameOrder)
        {
            yield return (_sampler.GetSeriesName(series), _ranges[series]);
        }
    }

    /// <summary>
    /// Takes the latest tick's sample of every series into its range. Nothing allocates and nothing grows:
    /// one pass over the ranges a tick, however long the run.
    /// </summary>
    public void RecordTheTick()
    {
        for (var series = 0; series < _ranges.Length; series++)
        {
            var value = _sampler.GetValue(series, sample: 0);
            _ranges[series] = _wereSampled ? _ranges[series].And(value) : MetricRange.Of(value);
        }

        _wereSampled = true;
    }

    // The sampler holds its series in the order their instruments were created, which depends on the order
    // code happened to run in. Ordinal order of the names is the same for every run, machine and culture, as
    // the metrics file of econ diag writes them (MetricJson).
    private static int[] InNameOrder(MetricSampler sampler)
    {
        var names = new string[sampler.SeriesCount];
        var series = new int[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = sampler.GetSeriesName(i);
            series[i] = i;
        }

        Array.Sort(names, series, StringComparer.Ordinal);
        return series;
    }
}
