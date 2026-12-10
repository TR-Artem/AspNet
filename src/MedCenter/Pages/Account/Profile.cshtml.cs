using System.ComponentModel.DataAnnotations;
using MedCenter.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MedCenter.Pages.Account;

[Authorize]
public class ProfileModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public ProfileModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    public class InputModel
    {
        [Required(ErrorMessage = "Укажите ФИО")]
        [StringLength(120, MinimumLength = 3, ErrorMessage = "ФИО: от 3 до 120 символов")]
        [Display(Name = "ФИО")]
        public string FullName { get; set; } = string.Empty;

        [StringLength(20)]
        [Display(Name = "Телефон")]
        public string? Phone { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string Email { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return NotFound();
        }

        Email = user.Email ?? string.Empty;
        Input.FullName = user.FullName;
        Input.Phone = user.Phone;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return NotFound();
        }

        Email = user.Email ?? string.Empty;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        user.FullName = Input.FullName.Trim();
        user.Phone = Input.Phone?.Trim();
        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return Page();
        }

        // Обновляем cookie, иначе в шапке останется старое имя
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "Профиль обновлён.";
        return RedirectToPage();
    }
}
