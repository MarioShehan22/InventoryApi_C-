using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public class AppUser
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Role { get; set; } = Roles.Staff;

    public bool IsActive { get; set; } = true;

    /// <summary>Consecutive failed logins since the last success.</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>When set and in the future, the account is locked.</summary>
    public DateTime? LockoutEnd { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
