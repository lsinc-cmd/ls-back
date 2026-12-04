namespace LsBack.Infrastructure.Security;

public sealed record JwtOptions(
    string Issuer,
    string Audience,
    string Secret,
    int AccessTokenMinutes,
    int RefreshTokenDays)
{
    public override string ToString()
    {
        return $"JwtOptions {{ Issuer = {Issuer}, Audience = {Audience}, Secret = ***, " +
            $"AccessTokenMinutes = {AccessTokenMinutes}, RefreshTokenDays = {RefreshTokenDays} }}";
    }
}
