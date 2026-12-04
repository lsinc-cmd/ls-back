using LsBack.Infrastructure.Postgres.Configuration;
using LsBack.Infrastructure.Postgres.Persistence;
using LsBack.WebAPI.Configuration;
using LsBack.WebAPI.Endpoints;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddPostgres(builder.Configuration);
builder.Services.AddAuthWebApi(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health/db", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "healthy" })
        : Results.Json(new { status = "unhealthy" }, statusCode: 503));

app.MapAuthEndpoints();

app.Run();

public partial class Program;
