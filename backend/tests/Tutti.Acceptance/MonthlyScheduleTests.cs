// Traces to: L2-341
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Workflows;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class MonthlyScheduleTests
{
    // L2-341 AC1, AC2: day-of-month clamps 31st to Feb 28 / Apr 30 / leap Feb 29.
    [Fact]
    public void Monthly_by_day_clamps_end_of_month_dates()
    {
        var req = new ScheduleRequest("2027-01-31T09:00:00Z", MonthlyZone: "UTC", MonthlyRule: "day");
        Assert.Equal(DateTimeOffset.Parse("2027-02-28T09:00:00Z"), req.Next(DateTimeOffset.Parse("2027-01-31T09:00:00Z")));
        Assert.Equal(DateTimeOffset.Parse("2027-03-31T09:00:00Z"), req.Next(DateTimeOffset.Parse("2027-02-28T09:00:00Z")));
        Assert.Equal(DateTimeOffset.Parse("2027-04-30T09:00:00Z"), req.Next(DateTimeOffset.Parse("2027-03-31T09:00:00Z")));
        Assert.Equal(DateTimeOffset.Parse("2028-02-29T09:00:00Z"), req.Next(DateTimeOffset.Parse("2028-01-31T09:00:00Z")));
    }

    // L2-341 AC1, AC2: nth weekday repeats on the same ordinal weekday and clamps 5th to last.
    [Fact]
    public void Monthly_by_weekday_repeats_first_and_clamps_fifth_weekday()
    {
        // 2027-01-04 is the first Monday of January 2027.
        var firstMonday = new ScheduleRequest("2027-01-04T09:00:00Z", MonthlyZone: "UTC", MonthlyRule: "weekday");
        Assert.Equal(DateTimeOffset.Parse("2027-02-01T09:00:00Z"), firstMonday.Next(DateTimeOffset.Parse("2027-01-04T09:00:00Z")));
        Assert.Equal(DateTimeOffset.Parse("2027-03-01T09:00:00Z"), firstMonday.Next(DateTimeOffset.Parse("2027-02-01T09:00:00Z")));

        // 2027-05-31 is the 5th Monday of May 2027; June 2027 has only 4 Mondays (last is June 28).
        var fifthMonday = new ScheduleRequest("2027-05-31T09:00:00Z", MonthlyZone: "UTC", MonthlyRule: "weekday");
        Assert.Equal(DateTimeOffset.Parse("2027-06-28T09:00:00Z"), fifthMonday.Next(DateTimeOffset.Parse("2027-05-31T09:00:00Z")));
    }

    // L2-341 AC3, AC4: preserves local time across DST and skips missed months after downtime.
    [Fact]
    public void Monthly_preserves_local_time_across_dst_and_advances_past_downtime()
    {
        var req = new ScheduleRequest("2027-01-01T09:00:00-05:00", MonthlyZone: "America/Toronto", MonthlyRule: "day");
        // In July Toronto is EDT (-04:00), so 09:00 local is 13:00 UTC.
        var afterDowntime = req.Next(DateTimeOffset.Parse("2027-06-15T12:00:00Z"));
        Assert.Equal(DateTimeOffset.Parse("2027-07-01T13:00:00Z"), afterDowntime);
    }

    // L2-341 AC5: conflicting rules return 400; valid monthly rule is listed by GET /api/schedules.
    [Fact]
    public async Task Schedule_api_rejects_conflicting_rules_and_persists_monthly_schedule()
    {
        await using var node = await StartAsync();
        var start = node.Time.GetUtcNow().AddDays(2).ToString("O");
        var conflict = await node.Client.PostAsJsonAsync("/api/schedules", new
        {
            startAt = start,
            everySeconds = 3600,
            monthlyZone = "UTC",
            monthlyRule = "day",
            job = new { title = "Cleanup", prompt = "Audit." },
        });
        Assert.Equal(HttpStatusCode.BadRequest, conflict.StatusCode);

        var missingRule = await node.Client.PostAsJsonAsync("/api/schedules", new
        {
            startAt = start,
            monthlyZone = "UTC",
            job = new { title = "Cleanup", prompt = "Audit." },
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingRule.StatusCode);

        var created = await node.Client.PostAsJsonAsync("/api/schedules", new
        {
            startAt = start,
            monthlyZone = "UTC",
            monthlyRule = "weekday",
            job = new { title = "Monthly audit", prompt = "Audit." },
        });
        created.EnsureSuccessStatusCode();
        var list = (await node.Client.GetFromJsonAsync<JsonArray>("/api/schedules"))!;
        var entry = Assert.Single(list)!.AsObject();
        Assert.Equal("UTC", entry["monthlyZone"]!.GetValue<string>());
        Assert.Equal("weekday", entry["monthlyRule"]!.GetValue<string>());
    }
}
