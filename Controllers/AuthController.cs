using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InventoryApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ApiBase
{
    // Used to spend the same time on unknown usernames as on real ones (prevents user enumeration by timing).
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("dummy-password-for-timing");

    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;
    private readonly IAuditService _audit;
    private readonly SecurityOptions _security;

    public AuthController(AppDbContext db, ITokenService tokens, IAuditService audit, IOptions<SecurityOptions> security)
    {
        _db = db;
        _tokens = tokens;
        _audit = audit;
        _security = security.Value;
    }

    /// <summary>Log in. Returns a short-lived access token and a long-lived refresh token.</summary>
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var username = request.Username.Trim();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == username);

        if (user == null)
        {
            BCrypt.Net.BCrypt.Verify(request.Password, DummyHash);
            await _audit.LogAsync("LoginFailed", "Auth", null, $"Unknown username '{Truncate(username, 50)}'", usernameOverride: Truncate(username, 50));
            return Unauthorized(InvalidCredentials());
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow)
        {
            await _audit.LogAsync("LoginBlocked", "AppUser", user.Id.ToString(), "Login attempt while the account is locked", user.Username, user.Id);
            return LockedResponse(user.LockoutEnd.Value);
        }

        var passwordOk = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);

        if (!passwordOk || !user.IsActive)
        {
            if (user.IsActive)
            {
                user.FailedLoginCount++;

                if (user.FailedLoginCount >= _security.MaxFailedAttempts)
                {
                    user.FailedLoginCount = 0;
                    user.LockoutEnd = DateTime.UtcNow.AddMinutes(_security.LockoutMinutes);
                    await _db.SaveChangesAsync();
                    await _db.RevokeAllRefreshTokensAsync(user.Id);
                    await _audit.LogAsync("AccountLocked", "AppUser", user.Id.ToString(),
                        $"Locked for {_security.LockoutMinutes} minutes after too many failed logins", user.Username, user.Id);
                    return LockedResponse(user.LockoutEnd.Value);
                }

                await _db.SaveChangesAsync();
            }

            await _audit.LogAsync("LoginFailed", "AppUser", user.Id.ToString(), "Wrong password or inactive account", user.Username, user.Id);
            return Unauthorized(InvalidCredentials());
        }

        user.FailedLoginCount = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTime.UtcNow;

        var response = await IssueTokensAsync(user);
        await _audit.LogAsync("Login", "AppUser", user.Id.ToString(), null, user.Username, user.Id);

        // housekeeping: remove refresh tokens that expired more than 30 days ago
        var cutoff = DateTime.UtcNow.AddDays(-30);
        await _db.RefreshTokens.Where(t => t.ExpiresAt < cutoff).ExecuteDeleteAsync();

        return response;
    }

    /// <summary>Exchange a refresh token for a new access token + refresh token (the old refresh token is revoked).</summary>
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponse>> Refresh([FromBody] RefreshRequest request)
    {
        var hash = TokenService.HashToken(request.RefreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);

        if (stored == null)
            return Unauthorized(new ProblemDetails { Title = "Invalid refresh token.", Status = 401 });

        if (stored.RevokedAt != null)
        {
            // A revoked token is being reused: it may have been stolen. Kill every session of this user.
            await _db.RevokeAllRefreshTokensAsync(stored.UserId);
            await _audit.LogAsync("RefreshTokenReuse", "AppUser", stored.UserId.ToString(),
                "A revoked refresh token was used again. All sessions were revoked.", userIdOverride: stored.UserId);
            return Unauthorized(new ProblemDetails { Title = "Refresh token is no longer valid. Please log in again.", Status = 401 });
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
            return Unauthorized(new ProblemDetails { Title = "Refresh token expired. Please log in again.", Status = 401 });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == stored.UserId);
        if (user == null || !user.IsActive || (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow))
            return Unauthorized(new ProblemDetails { Title = "Account is not available.", Status = 401 });

        var response = await IssueTokensAsync(user, stored);
        return response;
    }

    /// <summary>Revoke a refresh token (log out of one device).</summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] RefreshRequest request)
    {
        var hash = TokenService.HashToken(request.RefreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);

        if (stored != null && stored.RevokedAt == null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await _audit.LogAsync("Logout", "AppUser", stored.UserId.ToString(), null, userIdOverride: stored.UserId);
        }

        return NoContent();
    }

    /// <summary>Revoke all refresh tokens of the current user (log out everywhere).</summary>
    [Authorize]
    [HttpPost("logout-all")]
    public async Task<IActionResult> LogoutAll()
    {
        var id = User.GetUserId();
        if (id == null) return Unauthorized();

        await _db.RevokeAllRefreshTokensAsync(id.Value);
        await _audit.LogAsync("LogoutAll", "AppUser", id.Value.ToString());
        return NoContent();
    }

    /// <summary>Get the currently logged-in user.</summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserInfo>> Me()
    {
        var id = User.GetUserId();
        var info = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new UserInfo { Id = u.Id, Username = u.Username, FullName = u.FullName, Role = u.Role })
            .FirstOrDefaultAsync();

        if (info == null) return Unauthorized();
        return info;
    }

    /// <summary>Change your own password. All your refresh tokens are revoked.</summary>
    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var id = User.GetUserId();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return Unauthorized();

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
        {
            ModelState.AddModelError(nameof(request.CurrentPassword), "Current password is incorrect.");
            return ValidationProblem(ModelState);
        }

        var error = PasswordPolicy.Validate(request.NewPassword);
        if (error != null)
        {
            ModelState.AddModelError(nameof(request.NewPassword), error);
            return ValidationProblem(ModelState);
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await _db.SaveChangesAsync();
        await _db.RevokeAllRefreshTokensAsync(user.Id);
        await _audit.LogAsync("PasswordChanged", "AppUser", user.Id.ToString());
        return NoContent();
    }

    // ---------------- helpers ----------------

    private async Task<LoginResponse> IssueTokensAsync(AppUser user, RefreshToken? replaced = null)
    {
        var (accessToken, accessExpires) = _tokens.CreateAccessToken(user);
        var (refreshToken, refreshHash, refreshExpires) = _tokens.CreateRefreshToken();

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = refreshExpires,
            CreatedByIp = HttpContext.Connection.RemoteIpAddress?.ToString()
        });

        if (replaced != null)
        {
            replaced.RevokedAt = DateTime.UtcNow;
            replaced.ReplacedByTokenHash = refreshHash;
        }

        await _db.SaveChangesAsync();

        return new LoginResponse
        {
            Token = accessToken,
            ExpiresAt = accessExpires,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = refreshExpires,
            User = new UserInfo { Id = user.Id, Username = user.Username, FullName = user.FullName, Role = user.Role }
        };
    }

    private static ProblemDetails InvalidCredentials() =>
        new() { Title = "Invalid username or password.", Status = 401 };

    private ObjectResult LockedResponse(DateTime lockoutEnd)
    {
        var minutes = Math.Max((int)Math.Ceiling((lockoutEnd - DateTime.UtcNow).TotalMinutes), 1);
        return StatusCode(423, new ProblemDetails
        {
            Title = "Account is locked because of too many failed login attempts.",
            Detail = $"Try again in about {minutes} minute(s), or ask an Admin to unlock the account.",
            Status = 423
        });
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
