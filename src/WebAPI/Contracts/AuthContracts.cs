using System.Text.Json.Serialization;

namespace LsBack.WebAPI.Contracts;

public sealed record RegisterRequest(string? Name, string? Email, string? Password);

public sealed record ValidateEmailRequest(string? Email, string? Code);

public sealed record SignInRequest(string? Email, string? Password);

public sealed record RefreshTokenRequest(string? RefreshToken);

public sealed record ResendEmailValidationCodeRequest(string? Email);

public sealed record StatusResponse(string Status);

public sealed record TokenResponse(string AccessToken, string RefreshToken, string TokenType, int ExpiresIn);

public sealed record ErrorResponse(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, string[]>? Errors = null);
