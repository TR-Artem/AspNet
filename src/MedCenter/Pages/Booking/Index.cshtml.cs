using System.ComponentModel.DataAnnotations;
using MedCenter.Data;
using MedCenter.Models;
using MedCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages.Booking;

[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly AppointmentManager _manager;

    public IndexModel(AppDbContext db, AppointmentManager manager)
    {
        _db = db;
        _manager = manager;
    }

    public class InputModel
    {
        [Required(ErrorMessage = "Опишите жалобу или причину визита")]
        [StringLength(1000, MinimumLength = 5,
            ErrorMessage = "Жалоба должна содержать от 5 до 1000 символов")]
        [Display(Name = "Жалоба / причина визита")]
        public string Complaint { get; set; } = string.Empty;

        [Display(Name = "Дополнительные услуги")]
        public List<int> ServiceIds { get; set; } = new();
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public TimeSlot Slot { get; private set; } = null!;
    public List<MedicalService> Services { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(int slotId)
    {
        var result = await LoadAsync(slotId);
        return result ?? Page();
    }

    public async Task<IActionResult> OnPostAsync(int slotId)
    {
        var loaded = await LoadAsync(slotId);
        if (loaded is not null)
        {
            return loaded;
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                         ?? string.Empty;

            var appointment = await _manager.CreateAsync(
                userId, slotId, Input.Complaint, Input.ServiceIds);

            var full = await _manager.LoadAsync(appointment.Id);
            TempData["Success"] =
                $"Вы записаны на {full.TimeSlot.StartAt:dd.MM.yyyy HH:mm}. Запись доступна в разделе «Мои записи».";

            return RedirectToPage("/MyAppointments/Index");
        }
        catch (AppointmentOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }
    }

    private async Task<IActionResult?> LoadAsync(int slotId)
    {
        var slot = await _db.TimeSlots
            .AsNoTracking()
            .Include(t => t.Room)
            .Include(t => t.DoctorProfile).ThenInclude(d => d.User)
            .Include(t => t.DoctorProfile).ThenInclude(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .FirstOrDefaultAsync(t => t.Id == slotId);

        if (slot is null)
        {
            return NotFound();
        }

        Slot = slot;

        Services = await _db.MedicalServices
            .AsNoTracking()
            .Where(s => s.IsActive)
            // SQLite не умеет ORDER BY по decimal, сортируем по названию
            .OrderBy(s => s.Name)
            .ToListAsync();

        return null;
    }
}
