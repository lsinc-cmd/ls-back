using LsBack.Infrastructure.Postgres.Configuration;
using LsBack.Infrastructure.Postgres.Persistence;
using LsBack.WebAPI.Configuration;
using LsBack.WebAPI.Contracts;
using LsBack.WebAPI.Controllers;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddPostgres(builder.Configuration);
builder.Services.AddAuthWebApi(builder.Configuration, builder.Environment);

var app = builder.Build();

app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (BadHttpRequestException exception) when (!context.Response.HasStarted)
    {
        context.Response.Clear();
        context.Response.StatusCode = exception.StatusCode;
        await context.Response.WriteAsJsonAsync(new ErrorResponse("INVALID_REQUEST"));
        return;
    }

    if (context.Response.StatusCode == StatusCodes.Status415UnsupportedMediaType &&
        !context.Response.HasStarted)
    {
        await context.Response.WriteAsJsonAsync(new ErrorResponse("INVALID_REQUEST"));
    }
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health/db", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "healthy" })
        : Results.Json(new { status = "unhealthy" }, statusCode: 503));

app.MapAuthController();

app.Run();

public partial class Program;
