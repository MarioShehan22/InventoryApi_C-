namespace InventoryApi.Services;

public class JwtSettings
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "InventoryApi";
    public string Audience { get; set; } = "InventoryApiClients";
    public int ExpiryMinutes { get; set; } = 60;
}
