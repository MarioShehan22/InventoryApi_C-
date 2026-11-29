using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public class RefreshToken
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public AppUser? User { get; set; }

    /// <summary>SHA-256 hash of the token. The raw token is never stored.</summary>
    [Required, StringLength(64)]
    public string TokenHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }

    [StringLength(45)]
    public string? CreatedByIp { get; set; }

    public DateTime? RevokedAt { get; set; }

    [StringLength(64)]
    public string? ReplacedByTokenHash { get; set; }
}
