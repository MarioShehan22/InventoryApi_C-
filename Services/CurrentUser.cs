using InventoryApi.Extensions;

namespace InventoryApi.Services;

public interface ICurrentUser
{
    int? UserId { get; }
    string Username { get; }
    string? IpAddress { get; }
}

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    private HttpContext? Context => _accessor.HttpContext;

    public int? UserId => Context?.User.GetUserId();

    public string Username =>
        Context == null ? "system" : (Context.User.FindFirst("unique_name")?.Value ?? "anonymous");

    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();
}
