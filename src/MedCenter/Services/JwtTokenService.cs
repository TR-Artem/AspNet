using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MedCenter.Models;
using Microsoft.IdentityModel.Tokens;

namespace MedCenter.Services;

/// <summary>Выпуск JWT для REST API. Срок жизни — не более 1 часа.</summary>
public class JwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public (string Token, DateTime ExpiresAt) CreateToken(ApplicationUser user, IList<string> roles)
    {
        var key = _configuration["Jwt:Key"]
                  ?? throw new InvalidOperationException("Не задан Jwt:Key");
        var issuer = _configuration["Jwt:Issuer"] ?? "MedCenter";
        var audience = _configuration["Jwt:Audience"] ?? "MedCenterApi";
        var lifetimeMinutes = _configuration.GetValue("Jwt:LifetimeMinutes", 60);
        if (lifetimeMinutes <= 0 || lifetimeMinutes > 60)
        {
            lifetimeMinutes = 60;
        }

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty)
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var expiresAt = DateTime.UtcNow.AddMinutes(lifetimeMinutes);
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
