namespace LsBack.Application.Auth.Models;

public sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresInSeconds);
