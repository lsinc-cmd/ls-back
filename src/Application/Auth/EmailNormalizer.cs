using System.Net.Mail;

namespace LsBack.Application.Auth;

public static class EmailNormalizer
{
    public static string Normalize(string email)
    {
        return email.Trim().ToLowerInvariant();
    }

    public static bool IsValid(string email)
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

        return address.Address == trimmed;
    }
}
