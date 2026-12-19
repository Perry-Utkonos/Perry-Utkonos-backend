using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Infrastructure;

public sealed class AuthJwtSettings
{
    public string Issuer { get; }
    public string Audience { get; }
    public TimeSpan Lifetime { get; }
    internal SymmetricSecurityKey Key { get; }

    public AuthJwtSettings(IConfiguration configuration, IHostEnvironment environment)
    {
        Issuer = configuration["Auth:Jwt:Issuer"] ?? "perry-api";
        Audience = configuration["Auth:Jwt:Audience"] ?? "perry-api";
        var minutes = configuration.GetValue("Auth:Jwt:AccessTokenMinutes", 10);
        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience) || minutes is < 1 or > 120)
            throw new InvalidOperationException("Задайте Auth:Jwt:Issuer, Audience и AccessTokenMinutes от 1 до 120.");
        Lifetime = TimeSpan.FromMinutes(minutes);
        var configuredKey = configuration["Auth:Jwt:SigningKey"];
        if (string.IsNullOrEmpty(configuredKey))
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Задайте Auth:Jwt:SigningKey длиной не менее 32 байт через переменные окружения или хранилище секретов.");
            // Development tokens expire on restart unless a persistent key is configured.
            Key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
        }
        else
        {
            var bytes = Encoding.UTF8.GetBytes(configuredKey);
            if (string.IsNullOrWhiteSpace(configuredKey) || bytes.Length < 32)
                throw new InvalidOperationException("Auth:Jwt:SigningKey должен содержать не менее 32 байт.");
            Key = new SymmetricSecurityKey(bytes);
        }
    }

    public TokenValidationParameters ValidationParameters => new()
    {
        ValidateIssuer = true, ValidIssuer = Issuer,
        ValidateAudience = true, ValidAudience = Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = Key,
        RequireSignedTokens = true, RequireExpirationTime = true,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(5),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = "name"
    };
}
