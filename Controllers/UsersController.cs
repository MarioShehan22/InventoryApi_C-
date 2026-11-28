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
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db) => _db = db;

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
            return Conflict(new ProblemDetails { Title = "This username is already taken.", Status = 409 });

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

    /// <summary>Update name, role or active status.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserResponse>> Update(int id, [FromBody] UserUpdateRequest request)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();

        var losesAdminAccess = user.Role == Roles.Admin && user.IsActive
                               && (request.Role != Roles.Admin || !request.IsActive);

        if (losesAdminAccess && await IsLastActiveAdmin(user.Id))
            return Conflict(new ProblemDetails
            {
                Title = "You cannot demote or deactivate the last active Admin.",
                Status = 409
            });

        user.FullName = request.FullName.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        await _db.SaveChangesAsync();

        var response = await Query(id);
        return response!;
    }

    /// <summary>Set a new password for a user.</summary>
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
        return NoContent();
    }

    /// <summary>Delete a user. You cannot delete yourself or the last active Admin.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();

        if (User.GetUserId() == id)
            return Conflict(new ProblemDetails { Title = "You cannot delete your own account.", Status = 409 });

        if (user.Role == Roles.Admin && user.IsActive && await IsLastActiveAdmin(user.Id))
            return Conflict(new ProblemDetails { Title = "You cannot delete the last active Admin.", Status = 409 });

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
