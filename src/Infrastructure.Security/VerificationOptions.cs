namespace LsBack.Infrastructure.Security;

public sealed record VerificationOptions(
    string CodePepper,
    int CodeLifetimeMinutes,
    int ResendCooldownSeconds,
    int MaxCodesPerHour,
    int MaxAttempts);
