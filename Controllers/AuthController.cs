using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AnnualR.Repositories;
using AnnualR.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace AnnualR.Controllers;

public record LoginRequest(string Email, string Password);

// Roles = all roles of the person. The frontend shows one button per role.
public record LoginResponse(string Token, int UserId, string Name, List<string> Roles);

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUserRepository _users;
    private readonly IConfiguration _config;

    public AuthController(IUserRepository users, IConfiguration config)
    {
        _users = users;
        _config = config;
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var user = await _users.GetByEmailAsync(request.Email);

        if (user == null || !PasswordService.Verify(request.Password, user.PasswordHash))
            return Unauthorized(new { message = "Invalid email or password" });

        var claims = new List<Claim>
        {
            new("sub", user.UserId.ToString()),
            new("name", user.Name),
            new("email", user.Email)
        };
        claims.AddRange(user.Roles.Select(r => new Claim("role", r)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: credentials);

        var tokenText = new JwtSecurityTokenHandler().WriteToken(token);

        return Ok(new LoginResponse(tokenText, user.UserId, user.Name, user.Roles));
    }
}
