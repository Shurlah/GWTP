using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace GWTP.Api.Infrastructure.Auth;

public class JwtService(IConfiguration config)
{
    private readonly string _secret = config["Jwt:Secret"]
        ?? throw new InvalidOperationException("Jwt:Secret is required");
    private readonly string _issuer = config["Jwt:Issuer"]
        ?? throw new InvalidOperationException("Jwt:Issuer is required");
    private readonly string _audience = config["Jwt:Audience"]
        ?? throw new InvalidOperationException("Jwt:Audience is required");

    public string GenerateToken(
        string userId,
        string role,
        Guid? stateId = null,
        Guid? operatorId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role),
        };

        if (stateId.HasValue)
            claims.Add(new("state_id", stateId.Value.ToString()));

        if (operatorId.HasValue)
            claims.Add(new("operator_id", operatorId.Value.ToString()));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
