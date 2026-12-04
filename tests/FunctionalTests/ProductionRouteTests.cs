using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LsBack.FunctionalTests;

[Collection(AuthApiCollection.Name)]
public sealed class ProductionRouteTests
{
    private const string CodeRoute = "/get-email-validation-code";

    private readonly AuthApiFactory _factory;

    public ProductionRouteTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_email_validation_code_route_does_not_exist_in_development()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(CodeRoute);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_email_validation_code_route_does_not_exist_in_production()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(Environments.Production));
        using var client = factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();

        Assert.Equal(Environments.Production, environment.EnvironmentName);

        var response = await client.GetAsync(CodeRoute);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
