using Tutti.Node.Clients;
using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Security;

namespace Tutti.Node.Api;

public static class JobEndpoints
{
    public static RouteGroupBuilder MapJobEndpoints(this RouteGroupBuilder api)
    {
        // L2-326. Keep this route off the client and paired tablet allowlists.
        api.MapGet("/gantt", (DateTimeOffset from, DateTimeOffset to, LedgerStore store,
            Presence.ComputerNames names, TimeProvider time, Scheduling.CapacityHistory capacity, CancellationToken cancellation) =>
        {
            if (from >= to) return Results.BadRequest();
            var now = time.GetUtcNow();
            var history = store.GanttHistory(from, to, now, cancellation);
            var computers = history.Attempts.Select(a => a.Node).Distinct().ToDictionary(id => id, id => names.NameOf(id));
            return Results.Ok(new
            {
                now, history.Incomplete, capacity = capacity.Read(from, to < now ? to : now),
                attempts = history.Attempts.Select(a => new
                {
                    a.JobId, a.Title, a.Node, computer = computers[a.Node], a.Start, a.End, a.Status
                })
            });
        });

        api.MapGet("/gantt/estimate/{id:guid}", (Guid id, Guid? node, LedgerStore ledger,
            Scheduling.DurationEstimator estimates, TimeProvider time) =>
        {
            if (ledger.GetJob(id) is not { } job) return Results.NotFound();
            var elapsed = job.Status == JobStatus.Running && job.StartedAt is { } start
                ? Math.Max(0, (time.GetUtcNow() - start).TotalSeconds) : 0;
            return Results.Ok(estimates.Estimate(job.Draft, node ?? job.Node, elapsed));
        });

        api.MapGet("/gantt/forecast", (int minutes, Scheduling.QueueForecast forecast, CancellationToken token) =>
            minutes is < 1 or > 43200 ? Results.BadRequest() : Results.Ok(forecast.Read(minutes, token)));

        // L2-020: submit a job draft.
        api.MapPost("/jobs", async (HttpContext context, JobSubmission submission, NodeHealth health, LedgerStore store,
            Scheduling.UnrunnableJobs warnings) =>
        {
            if (health.Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");

            // L2-068 AC6: a client's Idempotency-Key is checked before the body is read; the app's session sends none.
            string? key = null;
            if (context.Client() is not null && context.Request.Headers.TryGetValue(IdempotencyKeys.Header, out var keyValues))
            {
                key = keyValues.ToString();
                if (!IdempotencyKeys.IsValid(key))
                    return Invalid(new Dictionary<string, string[]> { [IdempotencyKeys.Header] = ["Use 1 to 128 characters: letters, digits and . _ : -"] },
                        ClientProblemCodes.IdempotencyKeyInvalid);
            }

            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var validation = JobDraftParser.Parse(document!.RootElement);
                if (!validation.IsValid) return Invalid(validation.Errors, validation.Code);

                var client = JobClientOf(context);
                if (validation.Draft!.RequiredCapabilities.Contains(Scheduling.Eligibility.Publish) &&
                    (client is not null || validation.Draft.Repository is null))
                    return Invalid(new Dictionary<string, string[]> { ["requiredCapabilities"] = ["Git publication requires an owner and a repository."] });
                if (client is not null && validation.Draft.RequiredCapabilities.Any(Settings.JobAccess.Restricted))
                    return Invalid(new Dictionary<string, string[]> { ["requiredCapabilities"] = ["Only the owner can let a job use a folder, a sign-in or a tool server."] });
                if (validation.Draft.RequiredCapabilities.Any(c => c.StartsWith(Settings.JobAccess.SignIn, StringComparison.Ordinal)))
                    return Invalid(new Dictionary<string, string[]> { ["requiredCapabilities"] = ["Only a step of a saved workflow can use a sign-in."] });
                // L2-073: callbacks are for client programs; the app's own jobs have none.
                if (validation.Callback is not null && client is null)
                    return Invalid(new Dictionary<string, string[]> { ["callback"] = ["Only client programs can ask for a callback."] });
                var idempotency = key is null ? null : new IdempotencyRequest(client!.Id, key, BodyHash(document.RootElement));
                var result = submission.Submit(validation.Draft!, client: client, idempotency: idempotency, callback: validation.Callback);
                // L2-068 AC3: the same key with another body.
                if (result.Code == JobSubmission.IdempotencyKeyReused)
                    return Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "The Idempotency-Key was used for another request",
                        detail: result.Message, extensions: new Dictionary<string, object?> { ["code"] = result.Code });
                if (result.Refused) return Invalid(new Dictionary<string, string[]> { ["dependsOn"] = [result.Message!] }, result.Code);
                if (result.Replayed) context.Response.Headers[IdempotencyKeys.ReplayedHeader] = "true";
                return Results.Accepted($"/api/jobs/{result.JobId}", new
                {
                    jobId = result.JobId,
                    status = result.Status.ToString(), lifecycle = result.Status.IsTerminal() ? "Done" : "Working",
                    deduplicated = result.Deduplicated,
                    waiting = warnings.WaitingFor(store.GetJob(result.JobId)), // L2-069
                });
            }
        });

        // L2-036 AC3: list jobs with filters and cursor paging.
        // L2-062 AC2: a client lists only the jobs it sent, with the same filters, order and paging.
        api.MapGet("/jobs", (HttpContext context, string? status, Guid? node, string? q, int? limit, string? cursor, int? within, string? place, JobQueries queries,
            Scheduling.UnrunnableJobs warnings) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (status is not null && !JobQueries.StatusGroups.ContainsKey(status))
                errors["status"] = [$"Must be one of {string.Join(", ", JobQueries.StatusGroups.Keys)}."];
            if (limit is < 1 or > JobQueries.MaxLimit) errors["limit"] = [$"Must be from 1 to {JobQueries.MaxLimit}."];
            if (cursor is not null && !JobQueries.IsValidCursor(cursor)) errors["cursor"] = ["Unknown cursor."];
            // L2-264: a recent window, and jobs on other computers or marked This computer only.
            if (within is < 1 or > JobQueries.MaxWithinMinutes) errors["within"] = [$"Must be from 1 to {JobQueries.MaxWithinMinutes} minutes."];
            if (place is not null && !JobQueries.Places.Contains(place)) errors["place"] = [$"Must be one of {string.Join(", ", JobQueries.Places)}."];
            if (errors.Count > 0) return Results.ValidationProblem(errors, title: "The query is not valid");

            var page = queries.List(new JobQuery(status, node, q, limit ?? 50, cursor, context.Client()?.Id, within, place), resolveTargets: true);
            return Results.Ok(page with { Items = page.Items.Select(warnings.Annotate).ToList() });
        });

        // L2-062 AC3: a job another client or the UI sent does not exist for a client.
        // L2-069: a queued job says why no computer has taken it, worked out as it is read.
        // L2-080: and the name of the computer that holds it, which a client can't read from the peers.
        api.MapGet("/jobs/{id:guid}", (HttpContext context, Guid id, LedgerStore store, Scheduling.UnrunnableJobs warnings, Presence.ComputerNames names,
            Storage.CurrentNode current, Workflows.WorkflowChaining chaining, Worker.JobWorker worker) =>
            Visible(context, store.GetJob(id)) is { } job
                ? Results.Ok(job with
                {
                    Evaluation = Ledger.Evaluation.For(job, worker.ActivityFor(id)?.Stage), Waiting = warnings.WaitingFor(job), NodeName = names.NameOf(job.Node),
                    // L2-308 AC8, L2-325: a client is not told what is on this computer or about owner workflows.
                    TargetRepository = context.Client() is null
                        ? TargetRepository.Of(job, current.Identity!.NodeId, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
                        : null,
                    RunsAfter = context.Client() is null ? chaining.RunsAfterForJob(job) : null,
                    WaitingOnIt = context.Client() is null ? chaining.WaitingOnJob(job.JobId) : null,
                })
                : JobNotFound(id));

        // L2-053 AC2: the job's full event history in ledger order.
        // L2-070: with Accept: text/event-stream, the job's live event stream instead, for its client or the owner.
        api.MapGet("/jobs/{id:guid}/events", async (HttpContext context, Guid id, LedgerStore store, ClientStreams streams, JobEventStream stream,
            ILoggerFactory loggers) =>
        {
            if (context.Client() is not null && Visible(context, store.GetJob(id)) is null) return JobNotFound(id);
            if (!IsStreamRequest(context.Request))
            {
                var events = store.EventsFor(id);
                return events.Count == 0 ? JobNotFound(id) : Results.Ok(events);
            }
            if (store.GetJob(id) is null) return JobNotFound(id);

            // L2-070 AC6: at most 20 open streams per token; AC7: revoking the token closes them.
            var client = context.Client();
            using var lease = client is null ? null : streams.TryOpen(client.Id);
            if (client is not null && lease is null)
                return Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many open streams",
                    detail: $"A token can hold {ClientStreams.MaxPerToken} open streams. Close one first.");

            loggers.CreateLogger("Tutti.Node.Api.JobEventStream").LogInformation("{Who} follows job {JobId} at {Address}",
                client?.Name ?? "The owner", id, JobEventStream.LoggedAddress(context.Request));
            using var stop = EventEndpoints.StreamLifetime(context, lease?.Closed ?? default);
            // L2-071 AC3: ?include=status leaves the output out.
            var withOutput = !string.Equals(context.Request.Query["include"], "status", StringComparison.OrdinalIgnoreCase);
            await stream.RunAsync(context, id, withOutput, stop.Token);
            return Results.Empty;
        });

        // L2-027: cancel. A Blocked or Queued job is Cancelled at once; the node running a Running job stops its agent
        // when JobCancelRequested reaches it and writes JobCancelled (slice 054).
        api.MapPost("/jobs/{id:guid}/cancel", (HttpContext context, Guid id, LedgerStore store, LocalLedger ledger) =>
        {
            // L2-067 AC2: a client cancels only the jobs it sent; any other job is 404 to it.
            if (Visible(context, store.GetJob(id)) is not { } job) return JobNotFound(id);
            if (job.Status.IsTerminal())
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "The job has already finished",
                    detail: $"The job is {job.Status} and cannot be cancelled.");
            if (!job.CancelRequested) ledger.Record(new JobCancelRequested { JobId = id, Client = JobClientOf(context) });
            var now = store.GetJob(id)!;
            return Results.Accepted($"/api/jobs/{id}", new { jobId = id, status = now.Status.ToString(), now.Lifecycle, cancelRequested = now.CancelRequested });
        });

        // L2-027 AC3: retry. A Failed or Cancelled job is submitted again as a new job with the same draft and retryOf (slice 055).
        api.MapPost("/jobs/{id:guid}/retry", (Guid id, LedgerStore store, JobSubmission submission, NodeHealth health,
            Workflows.Interventions interventions) =>
        {
            if (health.Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");
            if (store.GetJob(id) is not { } job) return JobNotFound(id);
            if (job.Status is not (JobStatus.Failed or JobStatus.Cancelled))
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Only a failed or cancelled job can be retried",
                    detail: $"The job is {job.Status}.");
            var result = submission.Submit(job.Draft, retryOf: id);
            if (result.Refused) return Invalid(new Dictionary<string, string[]> { ["dependsOn"] = [result.Message!] }, result.Code);
            if (!result.Deduplicated) interventions.Record(Workflows.InterventionKinds.Retry, id); // L2-269 AC2
            return Results.Accepted($"/api/jobs/{result.JobId}", new
            {
                jobId = result.JobId,
                status = result.Status.ToString(), lifecycle = result.Status.IsTerminal() ? "Done" : "Working",
                deduplicated = result.Deduplicated,
                retryOf = id,
            });
        });

        // L2-074 AC7: Send callback again. One more try of a failed callback, from the computer that took the job, the
        // only one with its secret; an owner route, so a client token is refused (ClientRoutes). Answers the job.
        api.MapPost("/jobs/{id:guid}/callback/retry", async (Guid id, LedgerStore store, Callbacks.CallbackSecrets secrets,
            Callbacks.CallbackDispatcher dispatcher, Scheduling.UnrunnableJobs warnings) =>
        {
            if (store.GetJob(id) is not { } job) return JobNotFound(id);
            static IResult Conflict(string title, string detail) =>
                Results.Problem(statusCode: StatusCodes.Status409Conflict, title: title, detail: detail);
            if (job.Callback is not { } callback)
                return Conflict("The job has no callback", "Only a client program's job can ask for a callback.");
            if (secrets.Find(id) is null)
                return Conflict("Only the computer that took the job can send its callback",
                    "The callback is signed with a secret that only the computer that took the job keeps.");
            if (callback.State != JobCallback.Failed)
                return Conflict("Only a failed callback can be sent again", $"The callback is {callback.State}.");
            if (!await dispatcher.SendAgainAsync(id))
                return Conflict("The callback is being sent", "Wait for this try to finish.");
            var now = store.GetJob(id)!;
            return Results.Ok(now with { Waiting = warnings.WaitingFor(now) });
        });

        // L2-340: send an owner-only message to steer a running job in its same checkout.
        api.MapGroup("/jobs/{id:guid}/messages").RequireOwner().MapPost("", async (HttpContext context, Guid id, LedgerStore store, LocalLedger ledger,
            Security.Redactor redactor, Workflows.Interventions interventions) =>
        {
            if (store.GetJob(id) is not { } job) return JobNotFound(id);
            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var root = document!.RootElement;
                if (root.ValueKind != System.Text.Json.JsonValueKind.Object)
                    return Invalid(new Dictionary<string, string[]> { [""] = ["Expected a JSON object."] });
                var text = root.TryGetProperty("text", out var t) && t.ValueKind == System.Text.Json.JsonValueKind.String ? t.GetString()?.Trim() : null;
                if (string.IsNullOrEmpty(text) || text.Length > JobMessageSent.MaxLength)
                    return Invalid(new Dictionary<string, string[]> { ["text"] = [$"Enter a message of 1 to {JobMessageSent.MaxLength} characters."] });
                var messageId = Guid.NewGuid();
                if (root.TryGetProperty("messageId", out var m) && m.ValueKind != System.Text.Json.JsonValueKind.Null)
                {
                    if (m.ValueKind != System.Text.Json.JsonValueKind.String || !Guid.TryParse(m.GetString(), out messageId) || messageId == Guid.Empty)
                        return Invalid(new Dictionary<string, string[]> { ["messageId"] = ["Must be a valid UUID."] });
                }
                if (job.Messages?.FirstOrDefault(x => x.MessageId == messageId) is { } existing)
                    return Results.Ok(existing);
                var safe = redactor.Redact(text);
                ledger.Record(new JobMessageSent { JobId = id, MessageId = messageId, Text = safe });
                if (!job.Status.IsTerminal()) interventions.Record(Workflows.InterventionKinds.Message, jobId: id);
                var saved = store.GetJob(id)?.Messages?.FirstOrDefault(x => x.MessageId == messageId);
                return Results.Accepted($"/api/jobs/{id}", saved);
            }
        });

        // L2-030, L2-038 AC1: the job's output, as an SSE stream (snapshot, output, end) or as plain text.
        api.MapGet("/jobs/{id:guid}/output", OutputEndpoint.HandleAsync);
        api.MapJobArtifacts();
        api.MapArtifactLibrary();

        return api;
    }

    /// <summary>Whether the request asks for a Server-Sent Events stream (L2-070).</summary>
    public static bool IsStreamRequest(HttpRequest request) =>
        HttpMethods.IsGet(request.Method)
        && request.Headers.Accept.Any(a => a?.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>SHA-256 of the body's JSON text as sent, so the same bytes give the same hash (L2-068).</summary>
    private static string BodyHash(System.Text.Json.JsonElement body) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(body.GetRawText())));

    /// <summary>The client that sent this request, as a job records it (L2-062): its token's name now, and its kind.</summary>
    private static JobClient? JobClientOf(HttpContext context) => context.Client() is { } c
        ? new JobClient(c.Id, c.Name, c.AllowedOrigins.Count > 0 ? ClientKind.Web : ClientKind.Cli)
        : null;

    /// <summary>The job if the request may see it: the UI sees every job, a client only the jobs it sent (L2-062).</summary>
    public static JobState? Visible(HttpContext context, JobState? job) =>
        job is null || context.Client() is not { } client || job.Client?.Id == client.Id ? job : null;

    public static IResult JobNotFound(Guid id) =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Job not found", detail: $"There is no job {id}.");

    /// <summary>A 400 problem listing each invalid field, with an optional machine-readable error code.</summary>
    public static IResult Invalid(IDictionary<string, string[]> errors, string? code = null) =>
        Results.ValidationProblem(errors, title: "The job draft is not valid",
            extensions: code is null ? null : new Dictionary<string, object?> { ["code"] = code });
}
