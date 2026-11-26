
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Route("api/auth")]
[RequestSizeLimit(32_768)]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IConfiguration _configuration;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _configuration = configuration;
    }

    // =====================================================
    // 1. REGISTER USER
    // POST: api/auth/register
    // =====================================================

    [AllowAnonymous]
    [HttpPost("register"), EnableRateLimiting("auth-register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request)
    {
        var fullName = request.FullName.Trim();
        var email = request.Email.Trim();

        // Check for an existing user.
        var existingUser =
            await _userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            return Conflict(new
            {
                message = "Email is already registered."
            });
        }

        // Public registration only allows Viewer role.
        const string defaultRole = "Viewer";

        if (!await _roleManager.RoleExistsAsync(defaultRole))
        {
            return StatusCode(503, new
            {
                message =
                    "Registration is temporarily unavailable."
            });
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            CreatedAt = DateTime.UtcNow
        };

        // ASP.NET Core Identity securely hashes passwords.
        var result = await _userManager.CreateAsync(
            user,
            request.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "User registration failed.",
                errors = result.Errors.Select(
                    error => error.Description)
            });
        }

        // Assign Viewer role.
        var roleResult =
            await _userManager.AddToRoleAsync(
                user,
                defaultRole);

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);

            return StatusCode(500, new
            {
                message =
                    "Could not complete user registration."
            });
        }

        // Never return passwords or password hashes.
        return StatusCode(201, new
        {
            message = "User registered successfully.",
            user = new
            {
                user.Id,
                user.FullName,
                user.Email,
                Role = defaultRole
            }
        });
    }

    // =====================================================
    // 2. LOGIN USER
    // POST: api/auth/login
    // =====================================================

    [AllowAnonymous]
    [HttpPost("login"), EnableRateLimiting("auth-login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request)
    {
        var email = request.Email.Trim();

        // Find user by email.
        var user =
            await _userManager.FindByEmailAsync(email);

        // Do not reveal whether an email exists.
        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        // Reject locked accounts.
        if (await _userManager.IsLockedOutAsync(user))
        {
            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        // Verify password using ASP.NET Core Identity.
        var isPasswordValid =
            await _userManager.CheckPasswordAsync(
                user,
                request.Password);

        if (!isPasswordValid)
        {
            // Record failed attempts for lockout protection.
            if (_userManager.SupportsUserLockout &&
                await _userManager.GetLockoutEnabledAsync(user))
            {
                await _userManager.AccessFailedAsync(user);
            }

            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        // A suspended account is told so only after proving the password, so this reveals nothing
        // to someone guessing which emails are registered.
        if (user.DeactivatedAt is not null)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "This account has been deactivated. Contact a Rakawarana administrator."
            });
        }

        // Reset failed attempts after successful login.
        if (_userManager.SupportsUserLockout &&
            await _userManager.GetLockoutEnabledAsync(user))
        {
            await _userManager.ResetAccessFailedCountAsync(user);
        }

        // Retrieve assigned roles.
        var roles =
            await _userManager.GetRolesAsync(user);

        // Generate JWT access token.
        var (accessToken, expiresAtUtc) =
            GenerateJwtToken(user, roles);

        // Return token and safe user information.
        return Ok(new
        {
            message = "Login successful.",
            accessToken,
            tokenType = "Bearer",
            expiresAtUtc,
            expiresInSeconds = 3600,
            user = new
            {
                user.Id,
                user.FullName,
                user.Email,
                Roles = roles
            }
        });
    }

    // =====================================================
    // 3. GENERATE JWT ACCESS TOKEN
    // =====================================================

    private (string Token, DateTime ExpiresAtUtc)
        GenerateJwtToken(
            ApplicationUser user,
            IEnumerable<string> roles)
    {
        // Read JWT settings from configuration/User Secrets.
        var jwtKey = _configuration["Jwt:Key"];

        var jwtIssuer = _configuration["Jwt:Issuer"];

        var jwtAudience = _configuration["Jwt:Audience"];

        if (string.IsNullOrWhiteSpace(jwtKey))
        {
            throw new InvalidOperationException(
                "JWT signing key is not configured.");
        }

        if (string.IsNullOrWhiteSpace(jwtIssuer))
        {
            throw new InvalidOperationException(
                "JWT issuer is not configured.");
        }

        if (string.IsNullOrWhiteSpace(jwtAudience))
        {
            throw new InvalidOperationException(
                "JWT audience is not configured.");
        }

        // Decode the Base64 signing key.
        byte[] jwtKeyBytes;

        try
        {
            jwtKeyBytes =
                Convert.FromBase64String(jwtKey);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException(
                "JWT signing key must be valid Base64.",
                ex);
        }

        if (jwtKeyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "JWT signing key must be at least 32 bytes.");
        }

        // Create signing credentials.
        var securityKey =
            new SymmetricSecurityKey(jwtKeyBytes);

        var credentials =
            new SigningCredentials(
                securityKey,
                SecurityAlgorithms.HmacSha256);

        // Create JWT claims.
        var claims = new List<Claim>
        {
            new Claim(
                JwtRegisteredClaimNames.Sub,
                user.Id),

            new Claim(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new Claim(
                "fullName",
                user.FullName),

            new Claim(
                "security_stamp",
                user.SecurityStamp ?? throw new InvalidOperationException("User security stamp is missing."))
        };

        // Add email claim if available.
        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(
                JwtRegisteredClaimNames.Email,
                user.Email));
        }

        // Add one role claim per assigned role.
        // Program.cs uses RoleClaimType = "role".
        foreach (var role in roles)
        {
            claims.Add(new Claim("role", role));
        }

        var now = DateTime.UtcNow;

        // Access token expires in 1 hour.
        var expiresAtUtc = now.AddHours(1);

        // Generate signed JWT.
        var jwtToken = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtAudience,
            claims: claims,
            notBefore: now,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        // Convert JWT to a compact string.
        var tokenHandler =
            new JwtSecurityTokenHandler();

        var tokenString =
            tokenHandler.WriteToken(jwtToken);

        return (tokenString, expiresAtUtc);
    }
}
