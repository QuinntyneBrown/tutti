namespace Tutti.Node.Scheduling;

public sealed record IdlePeriod(Guid Node, int Slot, DateTimeOffset Start, DateTimeOffset End, string Reason);
public sealed record GapSummary(Guid? Node, int Slots, int Occupied, double Hours, double Busy, double Unavailable,
    DateTimeOffset? FirstGap, DateTimeOffset? QueueEnd, IdlePeriod[] Gaps, GapSummary[] Computers)
{
    public double Needed => Math.Max(0, Hours - Busy);
    public double? Percent => Hours > 0 ? Math.Clamp(Busy / Hours * 100, 0, 100) : null;

    public static GapSummary Measure(Forecast plan)
    {
        var duration = (plan.Until - plan.Now).TotalHours;
        var bySlot = plan.Attempts.ToLookup(a => (a.Node, a.Slot));
        var knownEnd = plan.Deferred == 0 && !plan.Incomplete && plan.Blocked.Count == 0;
        var computers = new List<GapSummary>();
        foreach (var pc in plan.Computers)
        {
            var available = (pc.Reason is "ready" or "busy" ? pc.Slots : 0) - pc.Unknown;
            var gaps = new List<IdlePeriod>();
            var busy = 0d;
            var last = plan.Now;
            for (var i = 1; i <= pc.Slots && available > 0; i++)
            {
                if (pc.UnknownSlots.Contains(i)) continue;
                var cursor = plan.Now;
                foreach (var a in bySlot[(pc.Id, i)].OrderBy(a => a.Start))
                {
                    if (a.Start > cursor) gaps.Add(new(pc.Id, i, cursor, a.Start, "Waiting for scheduled work or prerequisites"));
                    var end = a.End < plan.Until ? a.End : plan.Until;
                    busy += (end - a.Start).TotalHours;
                    if (a.End > last) last = a.End;
                    cursor = end;
                }
                if (cursor < plan.Until) gaps.Add(new(pc.Id, i, cursor, plan.Until,
                    plan.Blocked.Count + plan.Deferred > 0 ? "No further eligible work in this window" : "Queue empty"));
            }
            computers.Add(new(pc.Id, available, Math.Clamp(pc.Slots - pc.Free - pc.Unknown, 0, available),
                available * duration, busy, (pc.Slots - available) * duration, gaps.Min(g => (DateTimeOffset?)g.Start),
                knownEnd && available > 0 ? last : null, [.. gaps], []));
        }
        return new(null, computers.Sum(c => c.Slots), computers.Sum(c => c.Occupied), computers.Sum(c => c.Hours),
            computers.Sum(c => c.Busy), computers.Sum(c => c.Unavailable), computers.Min(c => c.FirstGap),
            computers.Max(c => c.QueueEnd), [], [.. computers]);
    }
}
