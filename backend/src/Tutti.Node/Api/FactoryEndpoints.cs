using Tutti.Node.Factory;
using Tutti.Node.Health;
using Tutti.Node.Seams;

namespace Tutti.Node.Api;

public static class FactoryEndpoints
{
    public static RouteGroupBuilder MapFactoryEndpoints(this RouteGroupBuilder api)
    {
        // L2-004: create a factory.
        api.MapPost("/factory", async (HttpContext context, FactoryService factories, NodeHealth health, ILogger<FactoryService> logger) =>
        {
            if (health.Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");

            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var (name, errors) = FactoryService.ParseName(document!.RootElement);
                if (name is null) return Results.ValidationProblem(errors, title: "The factory is not valid");

                CreateFactoryResult result;
                try { result = await factories.CreateAsync(name, context.RequestAborted); }
                catch (SecretStoreException ex)
                {
                    logger.LogError("The credential store refused the factory secret: {Error}", ex.Message);
                    return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The credential store is unavailable",
                        detail: "The factory secret could not be stored, so no factory was created.");
                }
                if (result.Conflict)
                    return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Already in a factory",
                        detail: "Leave the current factory before creating another.");
                return Results.Created("/api/factory", Describe(result.Membership!));
            }
        });

        // L2-005 AC1: the join code holds the secret, so it is never cached.
        api.MapGet("/factory/join-code", (HttpContext context, CurrentFactory current) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return current.Membership is { } m
                ? Results.Ok(new { joinCode = JoinCode.Encode(m.Name, m.Secret) })
                : Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not in a factory");
        });

        // L2-005 AC2-AC5: join with a code; failed attempts are limited.
        api.MapPost("/factory/join", async (HttpContext context, FactoryService factories, JoinAttemptLimiter limiter, NodeHealth health,
            ILogger<FactoryService> logger) =>
        {
            if (health.Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");
            if (limiter.RetryAfter() is { } wait)
            {
                context.Response.Headers.RetryAfter = ((int)wait.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many failed join attempts",
                    detail: $"Try again in {(int)wait.TotalSeconds} s.");
            }

            var (document, error) = await JsonBody.ReadAsync(context);
            if (error is not null) return error;
            using (document)
            {
                var root = document!.RootElement;
                var text = root.ValueKind == System.Text.Json.JsonValueKind.Object && root.TryGetProperty("joinCode", out var v)
                    && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;
                if (!JoinCode.TryDecode(text, out var name, out var secret))
                {
                    limiter.Fail();
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["joinCode"] = ["This join code is not valid. Check it and try again."] },
                        title: "The join code is not valid", extensions: new Dictionary<string, object?> { ["code"] = "join-code-invalid" });
                }

                CreateFactoryResult result;
                try { result = await factories.JoinAsync(name, secret, context.RequestAborted); }
                catch (SecretStoreException ex)
                {
                    logger.LogError("The credential store refused the factory secret: {Error}", ex.Message);
                    return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The credential store is unavailable",
                        detail: "The factory secret could not be stored, so this computer did not join.");
                }
                if (result.Conflict)
                    return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Already in a factory",
                        detail: "Leave the current factory before joining another.");
                return Results.Ok(Describe(result.Membership!));
            }
        });

        // L2-006: leave the factory, requeuing or cancelling the running jobs.
        api.MapPost("/factory/leave", async (HttpContext context, LeaveService leave) =>
        {
            var mode = RunningJobsMode.Requeue;
            if (context.Request.ContentLength is > 0 || context.Request.Headers.TransferEncoding.Count > 0)
            {
                var (document, error) = await JsonBody.ReadAsync(context);
                if (error is not null) return error;
                using (document)
                {
                    var root = document!.RootElement;
                    var errors = new Dictionary<string, string[]>();
                    if (root.ValueKind != System.Text.Json.JsonValueKind.Object) errors[""] = ["The body must be a JSON object."];
                    else
                    {
                        foreach (var p in root.EnumerateObject())
                            if (p.Name != "runningJobs") errors[p.Name] = ["Unknown property."];
                        if (root.TryGetProperty("runningJobs", out var value) && value.ValueKind != System.Text.Json.JsonValueKind.Null)
                        {
                            if (value.ValueKind == System.Text.Json.JsonValueKind.String && value.GetString() == "cancel") mode = RunningJobsMode.Cancel;
                            else if (value.ValueKind != System.Text.Json.JsonValueKind.String || value.GetString() != "requeue")
                                errors["runningJobs"] = ["Must be requeue or cancel."];
                        }
                    }
                    if (errors.Count > 0) return Results.ValidationProblem(errors, title: "The leave request is not valid");
                }
            }

            var result = await leave.LeaveAsync(mode, context.RequestAborted);
            if (result.NotMember) return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not in a factory");
            return Results.Ok(new { requeued = result.Requeued, cancelled = result.Cancelled });
        });

        // L2-004, L2-007 AC3: the factory this node is in, and whether its secret has changed.
        api.MapGet("/factory", (CurrentFactory current) =>
            current.Membership is { } m
                ? Results.Ok(new { factoryId = m.FactoryId, name = m.Name, status = current.SecretChanged ? "secret-changed" : "member" })
                : Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not in a factory"));

        // L2-007 AC1: rotate the factory secret.
        api.MapPost("/factory/rotate-secret", async (HttpContext context, SecretRotationService rotation, NodeHealth health, ILogger<SecretRotationService> logger) =>
        {
            if (health.Storage.Status == HealthState.Unhealthy)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Storage is unavailable");
            RotationResult result;
            try { result = await rotation.RotateAsync(context.RequestAborted); }
            catch (SecretStoreException ex)
            {
                logger.LogError("The credential store refused the new factory secret: {Error}", ex.Message);
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The credential store is unavailable",
                    detail: "The new secret could not be stored, so the secret was not rotated.");
            }
            if (result.NotMember) return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not in a factory");
            if (result.SecretChanged)
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "The factory secret has changed",
                    detail: "Enter a new join code before rotating.");
            return Results.Ok(new { factoryId = result.Membership!.FactoryId, name = result.Membership.Name, unreachable = result.Unreachable });
        });

        return api;
    }

    private static object Describe(FactoryMembership m) => new { factoryId = m.FactoryId, name = m.Name };
}
