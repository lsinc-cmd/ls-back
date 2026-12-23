using System.Net.Mail;

namespace LsBack.Application.Auth;

public static class EmailNormalizer
{
    public static string Normalize(string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        return email.Trim().ToLowerInvariant();
    }

    public static bool IsValid(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var trimmed = email.Trim();

        if (!MailAddress.TryCreate(trimmed, out var address))
        {
            return false;
        }

        return address.Address == trimmed && HasRoutableDomain(address.Host);
    }

    private static bool HasRoutableDomain(string domain)
    {
        var labels = domain.Split('.');

        return labels.Length > 1 && labels.All(label => label.Length > 0);
    }
}
