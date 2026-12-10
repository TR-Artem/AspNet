using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MedCenter.Pages.Account;

[Authorize]
public class AccessDeniedModel : PageModel
{
    public IActionResult OnGet()
    {
        // Авторизованный пользователь без нужной роли получает именно 403
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Page();
    }
}
