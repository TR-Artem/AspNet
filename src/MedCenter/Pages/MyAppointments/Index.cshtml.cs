using MedCenter.Models;
using MedCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using MedCenter.Data;

namespace MedCenter.Pages.MyAppointments;

[Authorize]
public class IndexModel : AppPageModel
{
    private readonly AppDbContext _db;
    private readonly IAuthorizationService _authorization;
    private readonly AppointmentManager _manager;

    public IndexModel(
        AppDbContext db,
        IAuthorizationService authorization,
        AppointmentManager manager)
    {
        _db = db;
        _authorization = authorization;
        _manager = manager;
    }

    public record AppointmentItem(Appointment Appointment, bool CanManage);

    public List<AppointmentItem> Items { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var appointments = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.Patient)
            .Include(a => a.TimeSlot).ThenInclude(t => t.Room)
            .Include(a => a.TimeSlot).ThenInclude(t => t.DoctorProfile).ThenInclude(d => d.User)
            .Include(a => a.TimeSlot).ThenInclude(t => t.DoctorProfile).ThenInclude(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .Include(a => a.Services).ThenInclude(s => s.MedicalService)
            .Where(a => a.PatientId == CurrentUserId)
            .OrderByDescending(a => a.TimeSlot.StartAt)
            .ToListAsync();

        // resource-based авторизация: решение по каждой конкретной записи
        foreach (var appointment in appointments)
        {
            var result = await _authorization.AuthorizeAsync(
                User, appointment, "CanManageAppointment");
            Items.Add(new AppointmentItem(appointment, result.Succeeded));
        }
    }

    /// <summary>AJAX: отмена своей записи. Возвращает JSON для обновления DOM.</summary>
    public async Task<IActionResult> OnPostCancelAsync(int id)
    {
        try
        {
            var appointment = await _manager.CancelAsync(id, CurrentUserId, IsAdmin);
            return new JsonResult(new
            {
                ok = true,
                id = appointment.Id,
                status = appointment.StatusCss,
                statusText = appointment.StatusText,
                message = "Запись отменена"
            });
        }
        catch (AppointmentOperationException ex)
        {
            return new JsonResult(new { ok = false, message = ex.Message })
            {
                StatusCode = ex.StatusCode
            };
        }
    }
}
