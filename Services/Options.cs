namespace InventoryApi.Services;

public class JwtSettings
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "InventoryApi";
    public string Audience { get; set; } = "InventoryApiClients";
    public int ExpiryMinutes { get; set; } = 30;
    public int RefreshTokenDays { get; set; } = 7;
}

public class SecurityOptions
{
    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    public int AuthRateLimitPerMinute { get; set; } = 10;
    public int GlobalRateLimitPerMinute { get; set; } = 300;
}

public class CompanyInfo
{
    public string Name { get; set; } = "My Company";
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Currency { get; set; } = "LKR";
}

public class AlertOptions
{
    public bool Enabled { get; set; } = true;
    public int CheckIntervalMinutes { get; set; } = 60;
    public int ExpiryWarningDays { get; set; } = 30;
}

public class EmailOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
}

public class TelegramOptions
{
    public bool Enabled { get; set; }
    public string BotToken { get; set; } = string.Empty;
    public string ChatId { get; set; } = string.Empty;
}

public class NotificationOptions
{
    public EmailOptions Email { get; set; } = new();
    public TelegramOptions Telegram { get; set; } = new();
}
