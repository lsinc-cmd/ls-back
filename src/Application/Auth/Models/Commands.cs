namespace LsBack.Application.Auth.Models;

public sealed record ValidationErrors(IReadOnlyDictionary<string, string[]> Fields);

public sealed record RegisterCommand(string Name, string Email, string Password);

public sealed record ValidateEmailCommand(string Email, string Code);

public sealed record SignInCommand(string Email, string Password);

public sealed record RefreshTokenCommand(string RefreshToken);

public sealed record ResendEmailValidationCodeCommand(string Email);
