using LsBack.Application.Auth.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LsBack.Infrastructure.Client.Email;

public static class EmailServiceCollectionExtensions
{
    public static IServiceCollection AddEmailSender(this IServiceCollection services, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(environment);

        if (environment.IsDevelopment())
        {
            services.AddSingleton<IEmailSender, DevelopmentEmailSender>();
        }
        else
        {
            services.AddSingleton<IEmailSender, NotConfiguredEmailSender>();
        }

        return services;
    }
}
