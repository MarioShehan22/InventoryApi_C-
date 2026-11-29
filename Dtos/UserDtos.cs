using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using InventoryApi.Models;

namespace InventoryApi.Dtos;

public class UserCreateRequest
{
    [Required, StringLength(50, MinimumLength = 3)]
    [RegularExpression("^[a-zA-Z0-9._-]+$", ErrorMessage = "Username may contain letters, digits, dot, underscore and hyphen only.")]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [RegularExpression("^(Admin|Staff)$", ErrorMessage = "Role must be Admin or Staff.")]
    public string Role { get; set; } = Roles.Staff;
}

public class UserUpdateRequest
{
    [Required, StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [RegularExpression("^(Admin|Staff)$", ErrorMessage = "Role must be Admin or Staff.")]
    public string Role { get; set; } = Roles.Staff;

    public bool IsActive { get; set; } = true;
}

public class ResetPasswordRequest
{
    [Required]
    public string NewPassword { get; set; } = string.Empty;
}

public class UserResponse
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsLocked { get; set; }
    public DateTime? LockoutEnd { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public static readonly Expression<Func<AppUser, UserResponse>> Projection = u => new UserResponse
    {
        Id = u.Id,
        Username = u.Username,
        FullName = u.FullName,
        Role = u.Role,
        IsActive = u.IsActive,
        IsLocked = u.LockoutEnd != null && u.LockoutEnd > DateTime.UtcNow,
        LockoutEnd = u.LockoutEnd,
        LastLoginAt = u.LastLoginAt,
        CreatedAt = u.CreatedAt
    };
}
