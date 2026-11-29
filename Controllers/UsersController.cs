using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

/// <summary>User management. Admin only.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = Roles.Admin)]
public class UsersController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public UsersController(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    /// <summary>List all users.</summary>
    [HttpGet]
    public async Task<ActionResult<List<UserResponse>>> GetAll()
    {
        var items = await _db.Users
            .AsNoTracking()
            .OrderBy(u => u.Username)
            .Select(UserResponse.Projection)
            .ToListAsync();

        return items;
    }

    /// <summary>Get one user.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserResponse>> GetById(int id)
    {
        var item = await Query(id);
        if (item == null) return NotFound();
        return item;
    }

    /// <summary>Create a user (Admin or Staff).</summary>
    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create([FromBody] UserCreateRequest request)
    {
        var error = PasswordPolicy.Validate(request.Password);
        if (error != null)
        {
            ModelState.AddModelError(nameof(request.Password), error);
            return ValidationProblem(ModelState);
        }

        var username = request.Username.Trim();
        if (await _db.Users.AnyAsync(u => u.Username == username))
            return Problem409("This username is already taken.");

        var user = new AppUser
        {
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            FullName = request.FullName.Trim(),
            Role = request.Role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var response = await Query(user.Id);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, response);
    }

    /// <summary>Update name, role or active status. Changing the role or deactivating logs the user out.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserResponse>> Update(int id, [FromBody] UserUpdateRequest request)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();

        var losesAdminAccess = user.Role == Roles.Admin && user.IsActive
                               && (request.Role != Roles.Admin || !request.IsActive);

        if (losesAdminAccess && await IsLastActiveAdmin(user.Id))
            return Problem409("You cannot demote or deactivate the last active Admin.");

        var sessionsInvalid = user.Role != request.Role || (user.IsActive && !request.IsActive);

        user.FullName = request.FullName.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        await _db.SaveChangesAsync();

        if (sessionsInvalid) await _db.RevokeAllRefreshTokensAsync(user.Id);

        var response = await Query(id);
        return response!;
    }

    /// <summary>Set a new password for a user. Their refresh tokens are revoked.</summary>
    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest request)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();

        var error = PasswordPolicy.Validate(request.NewPassword);
        if (error != null)
        {
            ModelState.AddModelError(nameof(request.NewPassword), error);
            return ValidationProblem(ModelState);
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await _db.SaveChangesAsync();
        await _db.RevokeAllRefreshTokensAsync(user.Id);
        await _audit.LogAsync("PasswordReset", "AppUser", user.Id.ToString(), $"Password reset for '{user.Username}'");
        return NoContent();
    }

    /// <summary>Unlock an account that was locked after too many failed logins.</summary>
    [HttpPost("{id:int}/unlock")]
    public async Task<IActionResult> Unlock(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();

        user.LockoutEnd = null;
        user.FailedLoginCount = 0;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("AccountUnlocked", "AppUser", user.Id.ToString(), $"Unlocked '{user.Username}'");
        return NoContent();
    }

    /// <summary>Force a user to log in again (revokes all their refresh tokens).</summary>
    [HttpPost("{id:int}/revoke-sessions")]
    public async Task<IActionResult> RevokeSessions(int id)
    {
        if (!await _db.Users.AnyAsync(u => u.Id == id)) return NotFound();

        await _db.RevokeAllRefreshTokensAsync(id);
        await _audit.LogAsync("SessionsRevoked", "AppUser", id.ToString());
        return NoContent();
    }

    /// <summary>Delete a user. You cannot delete yourself or the last active Admin.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();

        if (User.GetUserId() == id)
            return Problem409("You cannot delete your own account.");

        if (user.Role == Roles.Admin && user.IsActive && await IsLastActiveAdmin(user.Id))
            return Problem409("You cannot delete the last active Admin.");

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<bool> IsLastActiveAdmin(int userId) =>
        !await _db.Users.AnyAsync(u => u.Role == Roles.Admin && u.IsActive && u.Id != userId);

    private Task<UserResponse?> Query(int id) =>
        _db.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(UserResponse.Projection)
            .FirstOrDefaultAsync();
}
