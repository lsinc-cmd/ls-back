namespace LsBack.Domain.Auth;

public sealed class EmailVerificationCode
{
    private EmailVerificationCode()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string CodeHash { get; private set; } = string.Empty;

    public VerificationCodeStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static EmailVerificationCode Create(
        Guid userId,
        string codeHash,
        DateTimeOffset now,
        TimeSpan lifetime)
    {
        return new EmailVerificationCode
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CodeHash = codeHash,
            Status = VerificationCodeStatus.Active,
            Attempts = 0,
            CreatedAt = now,
            ExpiresAt = now + lifetime
        };
    }

    public bool IsActive(DateTimeOffset now)
    {
        return Status == VerificationCodeStatus.Active && ExpiresAt > now;
    }

    public void RegisterFailedAttempt()
    {
        Attempts++;
    }

    public void MarkUsed(DateTimeOffset now)
    {
        Status = VerificationCodeStatus.Used;
        UsedAt = now;
    }

    public void Supersede()
    {
        Status = VerificationCodeStatus.Superseded;
    }
}
