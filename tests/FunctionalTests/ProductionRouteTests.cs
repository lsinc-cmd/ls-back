using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LsBack.FunctionalTests;

[Collection(AuthApiCollection.Name)]
public sealed class ProductionRouteTests
{
    private const string LegacyCodeRoute = "/get-email-validation-code";

    private const string VersionedCodeRoute = "/api/v1/auth/get-email-validation-code";

    private readonly AuthApiFactory _factory;

    public ProductionRouteTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(LegacyCodeRoute)]
    [InlineData(VersionedCodeRoute)]
    public async Task Get_email_validation_code_route_does_not_exist_in_development(string route)
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(route);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(LegacyCodeRoute)]
    [InlineData(VersionedCodeRoute)]
    public async Task Get_email_validation_code_route_does_not_exist_in_production(string route)
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(Environments.Production));
        using var client = factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();

        Assert.Equal(Environments.Production, environment.EnvironmentName);

        var response = await client.GetAsync(route);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
