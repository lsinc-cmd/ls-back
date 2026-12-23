namespace LsBack.Application.Auth.Models;

public sealed record TokenPolicy(TimeSpan AccessTokenLifetime, TimeSpan RefreshTokenLifetime);
