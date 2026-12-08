using System.Globalization;
using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LsBack.Infrastructure.Security;

public static class SecurityServiceCollectionExtensions
{
    private const int MinimumSecretLength = 32;

    public static IServiceCollection AddAuthSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var jwtOptions = ReadJwtOptions(configuration);
        var verificationOptions = ReadVerificationOptions(configuration);

        var tokenPolicy = new TokenPolicy(
            TimeSpan.FromMinutes(jwtOptions.AccessTokenMinutes),
            TimeSpan.FromDays(jwtOptions.RefreshTokenDays));

        var verificationPolicy = new VerificationPolicy(
            TimeSpan.FromMinutes(verificationOptions.CodeLifetimeMinutes),
            TimeSpan.FromSeconds(verificationOptions.ResendCooldownSeconds),
            verificationOptions.MaxCodesPerHour,
            verificationOptions.MaxAttempts);

        services.AddSingleton(jwtOptions);
        services.AddSingleton(verificationOptions);
        services.AddSingleton(tokenPolicy);
        services.AddSingleton(verificationPolicy);

        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IVerificationCodeGenerator, VerificationCodeGenerator>();
        services.AddSingleton<IVerificationCodeHasher>(
            _ => new VerificationCodeHasher(verificationOptions.CodePepper));
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IAccessTokenGenerator, JwtAccessTokenGenerator>();

        return services;
    }

    private static JwtOptions ReadJwtOptions(IConfiguration configuration)
    {
        return new JwtOptions(
            ReadRequired(configuration, "Jwt:Issuer", 1),
            ReadRequired(configuration, "Jwt:Audience", 1),
            ReadRequired(configuration, "Jwt:Secret", MinimumSecretLength),
            ReadPositiveInt(configuration, "Jwt:AccessTokenMinutes", 15),
            ReadPositiveInt(configuration, "Jwt:RefreshTokenDays", 30));
    }

    private static VerificationOptions ReadVerificationOptions(IConfiguration configuration)
    {
        return new VerificationOptions(
            ReadRequired(configuration, "Verification:CodePepper", MinimumSecretLength),
            ReadPositiveInt(configuration, "Verification:CodeLifetimeMinutes", 15),
            ReadPositiveInt(configuration, "Verification:ResendCooldownSeconds", 60),
            ReadPositiveInt(configuration, "Verification:MaxCodesPerHour", 5),
            ReadPositiveInt(configuration, "Verification:MaxAttempts", 5));
    }

    private static string ReadRequired(IConfiguration configuration, string key, int minimumLength)
    {
        var value = configuration[key];

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{key} is not configured.");
        }

        if (value.Length < minimumLength)
        {
            throw new InvalidOperationException($"{key} must be at least {minimumLength} characters long.");
        }

        return value;
    }

    private static int ReadPositiveInt(IConfiguration configuration, string key, int defaultValue)
    {
        var value = configuration[key];

        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
        {
            throw new InvalidOperationException($"{key} must be a positive integer.");
        }

        return parsed;
    }
}
