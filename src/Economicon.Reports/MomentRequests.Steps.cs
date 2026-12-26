// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// The steps one thread takes for every outstanding request, in the order the requests were asked for:
/// waiting for a request's evidence, writing its manifest when the note is submitted, and giving a request
/// up when it is cancelled, when a stage fails or when the game closes.
/// </summary>
/// <remarks>
/// Only this thread ends a request, which is what keeps two steps for the same one from ending it twice, and
/// only it reads and drops the copy of the world a request is holding.
/// </remarks>
public sealed partial class MomentRequests
{
    private void TakeTheSteps()
    {
        while (true)
        {
            _toDo.Wait();
            Step step;
            lock (_gate)
            {
                if (_steps.Count == 0)
                {
                    return;
                }

                step = _steps.Dequeue();
            }

            Take(step);
        }
    }

    private void Take(Step step)
    {
        if (step.What.Ended)
        {
            return;
        }

        try
        {
            switch (step.Kind)
            {
                case StepOfARequest.Collect:
                    Collect(step.What);
                    break;
                case StepOfARequest.Publish:
                    Publish(step.What, step.Note!);
                    break;
                default:
                    GiveUp(step.What, HowAMomentEnded.Cancelled, stage: null, why: null);
                    break;
            }
        }
        catch (Exception failed)
        {
            // The top of the report thread: nothing above it can be told, and a request that throws must
            // still release what it holds and leave no folder a reader would count as a report.
            GiveUp(step.What, HowAMomentEnded.Failed, StageOf(step.Kind), failed.Message);
        }
    }

    private void Collect(Collecting what)
    {
        if (what.Request.CollectTheEvidence(_limits.EvidenceWait) || what.Request.Cancelled)
        {
            // A cancelled request is given up by its own step, which carries what the player did; this one
            // only stops collecting for it.
            return;
        }

        GiveUp(
            what,
            HowAMomentEnded.Failed,
            TheEvidence,
            FormattableString.Invariant(
                $"the picture and the copy of the world did not both arrive within {_limits.EvidenceWait}"));
    }

    private void Publish(Collecting what, string note)
    {
        if (what.Request.Cancelled)
        {
            return;
        }

        what.Request.Published(note);
        Ended(
            what, new MomentThatEnded(what.Report.Id, what.Report.Folder, HowAMomentEnded.Published, null, null));
    }

    private void GiveUp(Collecting what, HowAMomentEnded how, string? stage, string? why)
    {
        what.Request.Cancel();
        what.Report.Remove();
        Ended(what, new MomentThatEnded(what.Report.Id, what.Report.Folder, how, stage, why));
    }

    private void Ended(Collecting what, MomentThatEnded ended)
    {
        what.Ended = true;
        lock (_gate)
        {
            _outstanding.Remove(what);
        }

        what.Request.Dispose();
        _ended.Enqueue(ended);
    }

    // Why a press beyond the bound is refused, with the bound itself in it: a player who is told no is told
    // what he has to submit or cancel first, and an agent reading the log sees which limit it was.
    private static string AllThisRunCollectsAtOnce(int outstanding) =>
        FormattableString.Invariant(
            $"{outstanding} report requests are already collecting, which is all this run collects at once");

    // The stage a step that threw was at. Collecting swallows the failure of each piece of evidence into the
    // manifest, so what throws out of it is the report itself, as publishing is.
    private static string StageOf(StepOfARequest kind) =>
        kind == StepOfARequest.Collect ? TheEvidence : TheManifest;

    // Under _gate. One release a step, taken by the report thread in the order the steps were asked for.
    private void Enqueue(Collecting what, StepOfARequest kind, string? note)
    {
        _steps.Enqueue(new Step(what, kind, note));
        _toDo.Release();
    }

    // Under _gate. A handful at most, by the bound a press is counted against, so a scan is the whole of it.
    private Collecting? Find(MomentBeingCollected request)
    {
        foreach (var collecting in _outstanding)
        {
            if (ReferenceEquals(collecting.Request, request))
            {
                return collecting;
            }
        }

        return null;
    }

    private enum StepOfARequest
    {
        Collect,
        Publish,
        Cancel,
    }

    // One outstanding request: its folder, what the threads have told it, and whether it has ended - which
    // only the report thread writes, so a second step for a request that is already done does nothing.
    private sealed class Collecting(MomentReport report, MomentBeingCollected request)
    {
        internal MomentReport Report { get; } = report;

        internal MomentBeingCollected Request { get; } = request;

        internal bool Ended { get; set; }
    }

    private readonly record struct Step(Collecting What, StepOfARequest Kind, string? Note);
}
