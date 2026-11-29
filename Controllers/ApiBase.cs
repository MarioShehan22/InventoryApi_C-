using Microsoft.AspNetCore.Mvc;

namespace InventoryApi.Controllers;

/// <summary>Small helpers so controllers can return consistent ProblemDetails responses.</summary>
public abstract class ApiBase : ControllerBase
{
    protected ActionResult Problem400(string title, string? detail = null) =>
        BadRequest(new ProblemDetails { Title = title, Detail = detail, Status = 400 });

    protected ActionResult Problem404(string title) =>
        NotFound(new ProblemDetails { Title = title, Status = 404 });

    protected ActionResult Problem409(string title, string? detail = null) =>
        Conflict(new ProblemDetails { Title = title, Detail = detail, Status = 409 });
}
