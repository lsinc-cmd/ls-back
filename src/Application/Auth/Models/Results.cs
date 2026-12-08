namespace LsBack.Application.Auth.Models;

public enum RegisterStatus
{
    Accepted,
    ValidationError
}

public enum ValidateEmailStatus
{
    Verified,
    InvalidCode,
    ValidationError
}

public enum SignInStatus
{
    Succeeded,
    InvalidCredentials,
    EmailNotVerified,
    ValidationError
}

public enum RefreshTokenStatus
{
    Succeeded,
    InvalidToken,
    ValidationError
}

public enum ResendStatus
{
    Accepted,
    ValidationError
}

public sealed record RegisterResult(RegisterStatus Status, ValidationErrors? Errors = null);

public sealed record ValidateEmailResult(ValidateEmailStatus Status, ValidationErrors? Errors = null);

public sealed record SignInResult(SignInStatus Status, AuthTokens? Tokens = null, ValidationErrors? Errors = null);

public sealed record RefreshTokenResult(RefreshTokenStatus Status, AuthTokens? Tokens = null, ValidationErrors? Errors = null);

public sealed record ResendEmailValidationCodeResult(ResendStatus Status, ValidationErrors? Errors = null);
