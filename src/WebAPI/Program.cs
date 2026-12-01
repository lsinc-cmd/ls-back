using LsBack.Infrastructure.Postgres.Configuration;
using LsBack.Infrastructure.Postgres.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddPostgres(builder.Configuration);

var app = builder.Build();

app.MapGet("/health/db", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "healthy" })
        : Results.Json(new { status = "unhealthy" }, statusCode: 503));

app.Run();
