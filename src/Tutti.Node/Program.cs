var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var api = app.MapGroup("/api");
api.MapGet("/ping", () => Results.Ok());

app.Run();
