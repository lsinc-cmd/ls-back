namespace LsBack.Infrastructure.Security;

public sealed record VerificationOptions(
    string CodePepper,
    int CodeLifetimeMinutes,
    int ResendCooldownSeconds,
    int MaxCodesPerHour,
    int MaxAttempts)
{
    public override string ToString()
    {
        return $"VerificationOptions {{ CodePepper = ***, CodeLifetimeMinutes = {CodeLifetimeMinutes}, " +
            $"ResendCooldownSeconds = {ResendCooldownSeconds}, MaxCodesPerHour = {MaxCodesPerHour}, " +
            $"MaxAttempts = {MaxAttempts} }}";
    }
}
