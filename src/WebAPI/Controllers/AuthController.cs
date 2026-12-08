using LsBack.Application.Auth.Models;
using LsBack.Application.Auth.UseCases;
using LsBack.WebAPI.Configuration;
using LsBack.WebAPI.Contracts;

namespace LsBack.WebAPI.Controllers;

public static class AuthController
{
    public const string Prefix = "api/v1/auth";

    public static IEndpointRouteBuilder MapAuthController(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup(Prefix);

        auth.MapPost("/register", RegisterAsync);
        auth.MapPost("/validate-email", ValidateEmailAsync);
        auth.MapPost("/sign-in", SignInAsync);
        auth.MapPost("/refresh-token", RefreshTokenAsync);
        auth.MapPost("/resend-email-validation-code", ResendEmailValidationCodeAsync)
            .RequireRateLimiting(AuthRateLimitPolicies.Resend);

        return endpoints;
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        RegisterUseCase useCase,
        CancellationToken cancellationToken)
    {
        var command = new RegisterCommand(
            request.Name ?? string.Empty,
            request.Email ?? string.Empty,
            request.Password ?? string.Empty);

        var result = await useCase.ExecuteAsync(command, cancellationToken);

        if (result.Status == RegisterStatus.ValidationError)
        {
            return ValidationError(result.Errors);
        }

        return Results.Json(new StatusResponse("EMAIL_VERIFICATION_REQUIRED"), statusCode: 202);
    }

    private static async Task<IResult> ValidateEmailAsync(
        ValidateEmailRequest request,
        ValidateEmailUseCase useCase,
        CancellationToken cancellationToken)
    {
        var command = new ValidateEmailCommand(
            request.Email ?? string.Empty,
            request.Code ?? string.Empty);

        var result = await useCase.ExecuteAsync(command, cancellationToken);

        return result.Status switch
        {
            ValidateEmailStatus.Verified => Results.Ok(new StatusResponse("EMAIL_VERIFIED")),
            ValidateEmailStatus.InvalidCode => Results.Json(
                new ErrorResponse("INVALID_CODE"), statusCode: 400),
            _ => ValidationError(result.Errors)
        };
    }

    private static async Task<IResult> SignInAsync(
        SignInRequest request,
        SignInUseCase useCase,
        CancellationToken cancellationToken)
    {
        var command = new SignInCommand(
            request.Email ?? string.Empty,
            request.Password ?? string.Empty);

        var result = await useCase.ExecuteAsync(command, cancellationToken);

        return result.Status switch
        {
            SignInStatus.Succeeded => Results.Ok(ToTokenResponse(result.Tokens)),
            SignInStatus.InvalidCredentials => Results.Json(
                new ErrorResponse("INVALID_CREDENTIALS"), statusCode: 401),
            SignInStatus.EmailNotVerified => Results.Json(
                new ErrorResponse("EMAIL_VERIFICATION_REQUIRED"), statusCode: 403),
            _ => ValidationError(result.Errors)
        };
    }

    private static async Task<IResult> RefreshTokenAsync(
        RefreshTokenRequest request,
        RefreshTokenUseCase useCase,
        CancellationToken cancellationToken)
    {
        var command = new RefreshTokenCommand(request.RefreshToken ?? string.Empty);

        var result = await useCase.ExecuteAsync(command, cancellationToken);

        return result.Status switch
        {
            RefreshTokenStatus.Succeeded => Results.Ok(ToTokenResponse(result.Tokens)),
            RefreshTokenStatus.InvalidToken => Results.Json(
                new ErrorResponse("INVALID_REFRESH_TOKEN"), statusCode: 401),
            _ => ValidationError(result.Errors)
        };
    }

    private static async Task<IResult> ResendEmailValidationCodeAsync(
        ResendEmailValidationCodeRequest request,
        ResendEmailValidationCodeUseCase useCase,
        CancellationToken cancellationToken)
    {
        var command = new ResendEmailValidationCodeCommand(request.Email ?? string.Empty);

        var result = await useCase.ExecuteAsync(command, cancellationToken);

        if (result.Status == ResendStatus.ValidationError)
        {
            return ValidationError(result.Errors);
        }

        return Results.Json(new StatusResponse("CODE_SENT"), statusCode: 202);
    }

    private static TokenResponse ToTokenResponse(AuthTokens? tokens)
    {
        if (tokens is null)
        {
            throw new InvalidOperationException("A successful result must carry tokens.");
        }

        return new TokenResponse(tokens.AccessToken, tokens.RefreshToken, "Bearer", tokens.ExpiresInSeconds);
    }

    private static IResult ValidationError(ValidationErrors? errors)
    {
        return Results.Json(
            new ErrorResponse("VALIDATION_ERROR", errors?.Fields),
            statusCode: 400);
    }
}
