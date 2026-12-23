using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;
using LsBack.Application.Auth.UseCases;
using LsBack.Infrastructure.Client.Email;
using LsBack.Infrastructure.Security;
using LsBack.WebAPI.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LsBack.WebAPI.Configuration;

public static class AuthRateLimitPolicies
{
    public const string Resend = "resend";
}

public static class AuthServiceCollectionExtensions
{
    private const int DefaultResendLimitPerMinute = 10;

    public static IServiceCollection AddAuthWebApi(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddAuthSecurity(configuration);
        services.AddEmailSender(environment);

        services.AddScoped<RegisterUseCase>();
        services.AddScoped<ValidateEmailUseCase>();
        services.AddScoped<SignInUseCase>();
        services.AddScoped<RefreshTokenUseCase>();
        services.AddScoped<ResendEmailValidationCodeUseCase>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtOptions>((options, jwtOptions) =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtOptions.Secret)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = JwtRegisteredClaimNames.Name
                };
            });

        services.AddAuthorization();
        services.AddRateLimiter(options => ConfigureRateLimiter(options, configuration));

        return services;
    }

    private static void ConfigureRateLimiter(RateLimiterOptions options, IConfiguration configuration)
    {
        var permitLimit = ReadResendLimit(configuration);

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        options.OnRejected = async (context, cancellationToken) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            {
                context.HttpContext.Response.Headers.RetryAfter = Math
                    .Ceiling(retryAfter.TotalSeconds)
                    .ToString(CultureInfo.InvariantCulture);
            }

            await context.HttpContext.Response.WriteAsJsonAsync(
                new ErrorResponse("TOO_MANY_REQUESTS"), cancellationToken);
        };

        options.AddPolicy(AuthRateLimitPolicies.Resend, httpContext =>
        {
            var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ =>
                new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        });
    }

    private static int ReadResendLimit(IConfiguration configuration)
    {
        var value = configuration["RateLimit:ResendPerMinutePerIp"];

        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultResendLimitPerMinute;
        }

        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ||
            parsed <= 0)
        {
            throw new InvalidOperationException(
                "RateLimit:ResendPerMinutePerIp must be a positive integer.");
        }

        return parsed;
    }
}
