using System.Text.Json;
using Tutti.Node.Jobs;

namespace Tutti.Node.Workflows;

public sealed record ScheduleRequest(string StartAt, int? EverySeconds = null, string? WeeklyZone = null,
    JsonElement? Job = null, WorkflowDefinition? Definition = null, WorkflowParameterValue[]? Values = null, Guid? TemplateId = null,
    JobTemplateDefinition? JobTemplate = null, Guid[]? DependsOn = null, Guid[]? DependsOnWorkflows = null)
{
    public DateTimeOffset Start()
    {
        if (StartAt is null || StartAt.Length < 16 || !StartAt.Contains('T') ||
            !(StartAt.EndsWith('Z') || (StartAt[^6] is '+' or '-') && StartAt[^3] == ':') ||
            !JsonSerializer.SerializeToElement(StartAt).TryGetDateTimeOffset(out var start))
            throw new WorkflowException("Enter a start time with a UTC offset.");
        return start.ToUniversalTime();
    }

    public JobDraft Draft()
    {
        var parsed = JobDraftParser.Parse(Job!.Value);
        if (parsed.Draft is not { } draft)
            throw new WorkflowException(parsed.Errors.First().Value[0]);
        if (parsed.Callback is not null || draft.DependsOn.Count != 0 || draft.DependsOnWorkflows is { Count: > 0 } || draft.DedupKey is not null)
            throw new WorkflowException("Schedule a standalone job without dependencies, callbacks or a deduplication key.");
        if (draft.RequiredCapabilities.Any(c => c.StartsWith(Settings.JobAccess.SignIn, StringComparison.Ordinal)))
            throw new WorkflowException("Only a step of a saved workflow can use a sign-in.");
        return draft;
    }

    public JobDraft ResolveJob() => JobTemplate!.Resolve(Values);

    public WorkflowDefinition Resolve()
    {
        Definition!.Plan();
        if (Definition.Cards.Any(c => c.Loop is not null))
            throw new WorkflowException("Remove the workflow loop before scheduling.");
        return WorkflowParameters.Resolve(Definition, Values);
    }

    public string Validate()
    {
        if (DependsOn is { Length: > 0 } || DependsOnWorkflows is { Length: > 0 })
            throw new WorkflowException("Remove Runs after dependencies before scheduling.");
        if (EverySeconds is < 60 or > 31_536_000 || EverySeconds != null && WeeklyZone != null)
            throw new WorkflowException("Choose a weekly repeat or an interval from 60 to 31536000 seconds.");
        if (WeeklyZone != null && !TimeZoneInfo.TryFindSystemTimeZoneById(WeeklyZone, out _))
            throw new WorkflowException("Choose a known time zone.");
        var payloads = (Job is not null ? 1 : 0) + (Definition is not null ? 1 : 0) + (JobTemplate is not null ? 1 : 0);
        if (payloads != 1 || Job != null && Values != null)
            throw new WorkflowException("Supply either a job, a job template or a workflow with optional inputs.");
        if (Job != null) return Draft().Title;
        if (JobTemplate != null) return ResolveJob().Title;
        var resolved = Resolve();
        if (!ReferenceEquals(resolved, Definition)) resolved.Plan();
        return resolved.Title;
    }

    // Calculate from the original instant so a late tick never shifts the cadence.
    public DateTimeOffset? Next(DateTimeOffset now)
    {
        var start = Start();
        if (EverySeconds is int seconds)
        {
            var period = TimeSpan.FromSeconds(seconds).Ticks;
            var remaining = period - (now - start).Ticks % period;
            return DateTimeOffset.MaxValue - now < TimeSpan.FromTicks(remaining) ? null : now.AddTicks(remaining);
        }
        if (WeeklyZone is null) return null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(WeeklyZone);
        var first = TimeZoneInfo.ConvertTime(start, zone).DateTime;
        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var weeks = Math.Max(1, (local.Date - first.Date).Days / 7);
        for (; weeks <= (DateTime.MaxValue - first).Days / 7; weeks++)
        {
            var candidate = first.AddDays(weeks * 7);
            if (zone.IsInvalidTime(candidate)) continue;
            var offset = zone.IsAmbiguousTime(candidate)
                ? zone.GetAmbiguousTimeOffsets(candidate).Max() : zone.GetUtcOffset(candidate);
            var instant = new DateTimeOffset(candidate, offset).ToUniversalTime();
            if (instant > now) return instant;
        }
        return null;
    }
}
