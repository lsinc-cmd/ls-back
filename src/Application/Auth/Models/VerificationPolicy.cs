namespace LsBack.Application.Auth.Models;

public sealed record VerificationPolicy(
    TimeSpan CodeLifetime, TimeSpan ResendCooldown, int MaxCodesPerHour, int MaxAttempts);
