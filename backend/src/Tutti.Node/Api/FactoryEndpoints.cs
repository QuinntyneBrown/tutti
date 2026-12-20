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

        // L2-004: the factory this node is in.
        api.MapGet("/factory", (CurrentFactory current) =>
            current.Membership is { } m
                ? Results.Ok(Describe(m))
                : Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not in a factory"));

        return api;
    }

    private static object Describe(FactoryMembership m) => new { factoryId = m.FactoryId, name = m.Name };
}
