using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Auth.Application;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Infrastructure;

internal sealed class JwtTokenIssuer(AuthJwtSettings settings) : IAuthTokenIssuer
{
    public IssuedToken Issue(Guid userId, string username, Guid? sessionId = null, DateTimeOffset? deadline = null)
    {
        if (userId == Guid.Empty) throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        var now = DateTimeOffset.UtcNow;
        var expires = now.Add(settings.Lifetime);
        if (deadline.HasValue && deadline < expires) expires = deadline.Value;
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
             new Claim("name", username),
             new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
             new Claim(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)],
            now.UtcDateTime, expires.UtcDateTime,
            new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256));
        if (sessionId.HasValue)
            token.Payload["sid"] = sessionId.Value.ToString();
        return new IssuedToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
