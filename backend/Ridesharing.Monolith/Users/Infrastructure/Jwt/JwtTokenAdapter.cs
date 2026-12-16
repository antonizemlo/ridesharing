using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Ridesharing.Monolith.Users.Domain;
using Ridesharing.Monolith.Users.Service.Adapters;
using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Infrastructure.Jwt;

public sealed class JwtTokenAdapter(
    IOptions<JwtOptions> options) : IAccessTokenAdapter
{
    private readonly JwtOptions _options = options.Value;

    public LoginResponseDto GenerateToken(UserEntity user)
    {
        var now = DateTime.UtcNow;

        var expires = now.AddMinutes(
            _options.ExpirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_options.SigningKey));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: credentials);

        return new LoginResponseDto
        {
            AccessToken = new JwtSecurityTokenHandler()
                .WriteToken(token),

            ExpiresIn = checked(
                _options.ExpirationMinutes * 60)
        };
    }
}