# T19: every distribution the progress.md entry quotes, recomputed from the committed run files alone.
#   python -I work/bench-ab/t19/recompute.py        (run from the repository root)
#
# The budget half of the verdict is what this reads: ScenarioComparison.Passes is
# WithinTheTolerance && WithinItsOwnBudget, and JudgedRuns applies engine:diag-load's own budget
# (200 us median / 400 us 99th percentile / 2 ms maximum, EngineSuite.DiagLoadBudget) to every one of the
# twelve runs of the judged build. The plain sets are twelve plain passes back to back in the same window,
# so the two worst-of-12 distributions can be compared without the hour confounding them.
import csv
import glob
import json
import os
import statistics
import sys

OUT = os.path.join("work", "bench-ab", "t19")
MEDIAN_BUDGET = 200_000
P99_BUDGET = 400_000
MAX_BUDGET = 2_000_000


def quantiles(values):
    s = sorted(values)
    return {
        "n": len(s),
        "min": s[0],
        "median": statistics.median(s),
        "mean": round(statistics.mean(s), 1),
        "p90": s[min(len(s) - 1, int(0.9 * len(s)))],  # nearest rank, as T10's busy figures are
        "max": s[-1],
    }


def over(values, threshold):
    return sum(1 for v in values if v > threshold)


def fractions(values, budget, label):
    print(f"  {label} against the {budget} ns budget:")
    for fraction in (0.1, 0.25, 0.5, 0.75, 1.0):
        bound = int(budget * fraction)
        print(f"    over {int(fraction * 100):3d} % ({bound:9d} ns): {over(values, bound):3d} of {len(values)}")
    worst = max(values)
    print(f"    worst {worst} ns = {100.0 * worst / budget:.1f} % of budget; headroom {budget / worst:.2f}x")


def main():
    with open(os.path.join(OUT, "runs.csv"), newline="", encoding="utf-8") as handle:
        ab = list(csv.DictReader(handle))
    with open(os.path.join(OUT, "plain.csv"), newline="", encoding="utf-8") as handle:
        plain = list(csv.DictReader(handle))

    # Every figure below is read off the run files, not off the CSV, wherever the JSON carries it: the CSV is
    # a convenience and the JSON object is what econ actually printed.
    reports = []
    for row in ab:
        path = os.path.join(OUT, "run-%02d.json" % int(row["run"]))
        with open(path, encoding="utf-8") as handle:
            reports.append(json.load(handle))

    print(f"=== {len(reports)} --against runs, {len(plain)} plain sets of twelve ===")
    exits = [int(row["exit"]) for row in ab]
    print(f"exit codes: {sorted(set(exits))}; exit 0 in {exits.count(0)} of {len(exits)}")

    # The two routes to exit 1, apart: ScenarioComparison.Passes is WithinTheTolerance && WithinItsOwnBudget.
    tolerance_failures = []
    budget_failures = []
    for row, report in zip(ab, reports, strict=True):
        scenario = report["scenarios"][0]
        if not scenario["withinTheTolerance"]:
            tolerance_failures.append((row["run"], scenario["lowerBoundRatio"], scenario["upperBoundRatio"]))
        if scenario["budgetFailures"]:
            budget_failures.append((row["run"], scenario["budgetFailures"]))
    print(f"failed the tolerance: {len(tolerance_failures)} {tolerance_failures}")
    print(f"failed its own budget: {len(budget_failures)} {budget_failures}")

    ab_max = [s["scenarios"][0]["worstMaximumNanoseconds"] for s in reports]
    ab_p99 = [s["scenarios"][0]["worstPercentile99Nanoseconds"] for s in reports]
    ab_median = [s["scenarios"][0]["headMedianNanoseconds"] for s in reports]
    ab_hitches = [s["scenarios"][0]["worstHitches"] for s in reports]
    ab_bytes = [s["scenarios"][0]["worstAllocatedBytes"] for s in reports]

    print("\n--- the --against runs' worst-of-12 numbers (what the budget half judges) ---")
    print(f"worst-of-12 maximum:       {quantiles(ab_max)}")
    fractions(ab_max, MAX_BUDGET, "maximum")
    print(f"worst-of-12 99th percentile: {quantiles(ab_p99)}")
    fractions(ab_p99, P99_BUDGET, "99th percentile")
    print(f"head median of the median pair: {quantiles(ab_median)}")
    fractions(ab_median, MEDIAN_BUDGET, "median")
    print(f"worst hitches {max(ab_hitches)}, worst bytes {max(ab_bytes)}")

    print("\n--- the ratio and the interval (what the tolerance half judges) ---")
    ratios = [s["scenarios"][0]["medianRatio"] for s in reports]
    lower = [s["scenarios"][0]["lowerBoundRatio"] for s in reports]
    upper = [s["scenarios"][0]["upperBoundRatio"] for s in reports]
    print(f"median ratio: min {min(ratios):.4f} median {statistics.median(ratios):.4f} max {max(ratios):.4f}")
    print(f"lower bound (the verdict's): min {min(lower):.4f} max {max(lower):.4f}")
    print(f"upper bound: min {min(upper):.4f} max {max(upper):.4f}")

    print("\n--- the alternation: twelve plain passes back to back, same window ---")
    plain_max = [int(row["worstMaximumNanoseconds"]) for row in plain]
    plain_p99 = [int(row["worstPercentile99Nanoseconds"]) for row in plain]
    print(f"plain worst-of-12 maximum: {quantiles(plain_max)}")
    fractions(plain_max, MAX_BUDGET, "maximum")
    print(f"plain worst-of-12 99th percentile: {quantiles(plain_p99)}")
    print(
        "ratio of medians (A/B over plain): "
        f"{statistics.median(ab_max) / statistics.median(plain_max):.2f}x on the maximum, "
        f"{statistics.median(ab_p99) / statistics.median(plain_p99):.2f}x on the 99th percentile"
    )

    # The one thing that settles whether the alternation is what exposes the maximum: a plain pass, which the
    # plain verb judges on its own against the same budget, breaking that budget in the same window.
    print("\n--- plain passes over a budget of their own ---")
    for path in sorted(glob.glob(os.path.join(OUT, "plain-*.jsonl"))):
        with open(path, encoding="utf-8") as handle:
            for number, line in enumerate(handle, start=1):
                if not line.strip():
                    continue
                scenario = json.loads(line)["scenarios"][0]
                for failure in scenario["failures"]:
                    # The missing baseline is a failure of every plain pass in this worktree, for a reason
                    # that has nothing to do with a budget (questions.md, A2).
                    if "budget" in failure:
                        print(f"  {os.path.basename(path)} pass {number}: {failure}")

    print("\n--- the window ---")
    seconds = [float(row["seconds"]) for row in ab]
    print(f"--against wall clock: min {min(seconds)} median {statistics.median(seconds)} max {max(seconds)} s")
    plain_seconds = [float(row["seconds"]) for row in plain]
    print(f"plain set of twelve:  min {min(plain_seconds)} median {statistics.median(plain_seconds)} max {max(plain_seconds)} s")
    seeds = {s["seed"] for s in reports}
    built = {s["baseBuiltNow"] for s in reports}
    processors = {s["allowedProcessors"] for s in reports}
    print(f"distinct seeds {len(seeds)} of {len(reports)}; baseBuiltNow {built}; allowedProcessors {processors}")

    with open(os.path.join(OUT, "busy-samples.csv"), newline="", encoding="utf-8") as handle:
        busy = [float(row["busyPercent"]) for row in csv.DictReader(handle) if row["busyPercent"]]
    print(
        f"machine-wide busy share, {len(busy)} samples: min {min(busy):.2f} median {statistics.median(busy):.2f} "
        f"mean {statistics.mean(busy):.2f} p90 {sorted(busy)[int(0.9 * len(busy))]:.2f} max {max(busy):.2f}"
    )


if __name__ == "__main__":
    sys.exit(main())
