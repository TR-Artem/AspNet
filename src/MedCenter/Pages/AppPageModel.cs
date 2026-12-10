using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MedCenter.Pages;

/// <summary>Базовый PageModel с часто используемыми данными текущего пользователя.</summary>
public abstract class AppPageModel : PageModel
{
    protected string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    protected bool IsAdmin => User.IsInRole("Admin");

    protected string CurrentFullName =>
        User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? string.Empty;
}
