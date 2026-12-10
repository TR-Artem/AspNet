using System.ComponentModel.DataAnnotations;
using MedCenter.Data;
using MedCenter.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages.Admin;

[Authorize(Roles = "Admin")]
public class UsersModel : AppPageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;

    public UsersModel(UserManager<ApplicationUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public class CreateUserInput
    {
        [Required(ErrorMessage = "Укажите ФИО")]
        [StringLength(120, MinimumLength = 3, ErrorMessage = "ФИО: от 3 до 120 символов")]
        [Display(Name = "ФИО")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Укажите e-mail")]
        [EmailAddress(ErrorMessage = "Некорректный e-mail")]
        [Display(Name = "E-mail")]
        public string Email { get; set; } = string.Empty;

        [StringLength(20)]
        [Display(Name = "Телефон")]
        public string? Phone { get; set; }

        [Required(ErrorMessage = "Укажите пароль")]
        [MinLength(6, ErrorMessage = "Пароль не короче 6 символов")]
        [DataType(DataType.Password)]
        [Display(Name = "Пароль")]
        public string Password { get; set; } = string.Empty;

        [Required]
        [RegularExpression("^(Admin|Doctor|Patient)$", ErrorMessage = "Недопустимая роль")]
        [Display(Name = "Роль")]
        public string Role { get; set; } = "Patient";

        [Display(Name = "Специальность (для врача)")]
        public int? SpecialtyId { get; set; }
    }

    [BindProperty]
    public CreateUserInput Input { get; set; } = new();

    public record UserRow(ApplicationUser User, string Roles, bool IsLocked);

    public List<UserRow> Users { get; private set; } = new();
    public List<Specialty> Specialties { get; private set; } = new();
    public string[] AvailableRoles => new[] { "Patient", "Doctor", "Admin" };

    public async Task OnGetAsync()
    {
        await LoadAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        Specialty? specialty = null;
        if (Input.Role == "Doctor")
        {
            if (Input.SpecialtyId is null)
            {
                ModelState.AddModelError(nameof(Input.SpecialtyId),
                    "Для роли «Врач» выберите специальность");
                await LoadAsync();
                return Page();
            }

            specialty = await _db.Specialties
                .FirstOrDefaultAsync(s => s.Id == Input.SpecialtyId && s.IsActive);

            if (specialty is null)
            {
                ModelState.AddModelError(nameof(Input.SpecialtyId), "Специальность не найдена");
                await LoadAsync();
                return Page();
            }
        }

        var email = Input.Email.Trim();
        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            ModelState.AddModelError(nameof(Input.Email), "Пользователь с таким e-mail уже существует");
            await LoadAsync();
            return Page();
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = Input.FullName.Trim(),
            Phone = Input.Phone?.Trim(),
            LockoutEnabled = true
        };

        var result = await _userManager.CreateAsync(user, Input.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            await LoadAsync();
            return Page();
        }

        await _userManager.AddToRoleAsync(user, Input.Role);

        if (specialty is not null)
        {
            _db.DoctorProfiles.Add(new DoctorProfile
            {
                UserId = user.Id,
                Bio = string.Empty,
                ExperienceYears = 0,
                IsActive = true,
                Specialties = new List<DoctorSpecialty>
                {
                    new() { SpecialtyId = specialty.Id }
                }
            });
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = $"Пользователь {user.FullName} создан с ролью {Input.Role}.";
        return RedirectToPage();
    }

    /// <summary>AJAX: блокировка/разблокировка учётной записи.</summary>
    public async Task<IActionResult> OnPostToggleLockAsync(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return new JsonResult(new { ok = false, message = "Пользователь не найден" })
            {
                StatusCode = 404
            };
        }

        if (user.Id == CurrentUserId)
        {
            return new JsonResult(new { ok = false, message = "Нельзя заблокировать самого себя" })
            {
                StatusCode = 400
            };
        }

        var isLocked = user.LockoutEnd is not null && user.LockoutEnd > DateTimeOffset.UtcNow;
        user.LockoutEnabled = true;
        user.LockoutEnd = isLocked ? null : DateTimeOffset.UtcNow.AddYears(100);

        if (isLocked)
        {
            user.AccessFailedCount = 0;
        }

        await _userManager.UpdateAsync(user);

        if (!isLocked)
        {
            // Инвалидируем существующие cookie заблокированного пользователя
            await _userManager.UpdateSecurityStampAsync(user);
        }

        return new JsonResult(new
        {
            ok = true,
            id = user.Id,
            isLocked = !isLocked,
            message = isLocked ? "Пользователь разблокирован" : "Пользователь заблокирован"
        });
    }

    private async Task LoadAsync()
    {
        Specialties = await _db.Specialties
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .ToListAsync();

        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.FullName)
            .ToListAsync();

        Users = new List<UserRow>();
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var isLocked = user.LockoutEnd is not null && user.LockoutEnd > DateTimeOffset.UtcNow;
            Users.Add(new UserRow(user, string.Join(", ", roles), isLocked));
        }
    }
}
