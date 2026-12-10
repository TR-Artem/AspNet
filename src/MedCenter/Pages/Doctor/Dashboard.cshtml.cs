using MedCenter.Data;
using MedCenter.Models;
using MedCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages.Doctor;

[Authorize(Roles = "Doctor")]
public class DashboardModel : AppPageModel
{
    private readonly AppDbContext _db;
    private readonly AppointmentManager _manager;

    public DashboardModel(AppDbContext db, AppointmentManager manager)
    {
        _db = db;
        _manager = manager;
    }

    public DoctorProfile? Doctor { get; private set; }
    public List<Appointment> TodayAppointments { get; private set; } = new();
    public List<Appointment> Upcoming { get; private set; } = new();
    public List<TimeSlot> FreeSlots { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        Doctor = await _db.DoctorProfiles
            .AsNoTracking()
            .Include(d => d.User)
            .Include(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .FirstOrDefaultAsync(d => d.UserId == CurrentUserId);

        if (Doctor is null)
        {
            return NotFound("Профиль врача не найден");
        }

        var today = DateTime.Today;
        var now = DateTime.Now;

        TodayAppointments = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.Patient)
            .Include(a => a.TimeSlot).ThenInclude(t => t.Room)
            .Where(a => a.TimeSlot.DoctorProfileId == Doctor.Id
                        && a.TimeSlot.StartAt.Date == today
                        && a.Status != AppointmentStatus.Cancelled)
            .OrderBy(a => a.TimeSlot.StartAt)
            .ToListAsync();

        Upcoming = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.Patient)
            .Include(a => a.TimeSlot).ThenInclude(t => t.Room)
            .Where(a => a.TimeSlot.DoctorProfileId == Doctor.Id
                        && a.TimeSlot.StartAt.Date > today
                        && (a.Status == AppointmentStatus.Booked
                            || a.Status == AppointmentStatus.Confirmed))
            .OrderBy(a => a.TimeSlot.StartAt)
            .Take(30)
            .ToListAsync();

        FreeSlots = await _db.TimeSlots
            .AsNoTracking()
            .Where(t => t.DoctorProfileId == Doctor.Id
                        && t.StartAt.Date == today
                        && !t.IsBooked
                        && t.StartAt > now)
            .OrderBy(t => t.StartAt)
            .ToListAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostConfirmAsync(int id)
    {
        return await RunAsync(() => _manager.ConfirmAsync(id, CurrentUserId, IsAdmin),
            "Запись подтверждена");
    }

    public async Task<IActionResult> OnPostAttendanceAsync(int id, string attendance)
    {
        var attended = string.Equals(attendance, "attended", StringComparison.OrdinalIgnoreCase);
        return await RunAsync(
            () => _manager.MarkAttendanceAsync(id, CurrentUserId, IsAdmin, attended),
            attended ? "Отмечена явка пациента" : "Отмечена неявка пациента");
    }

    public async Task<IActionResult> OnPostBlockSlotAsync(int slotId)
    {
        try
        {
            var slot = await _manager.ToggleSlotBlockAsync(slotId, CurrentUserId, IsAdmin);
            return new JsonResult(new
            {
                ok = true,
                slotId = slot.Id,
                isBlocked = slot.IsBlocked,
                message = slot.IsBlocked ? "Слот заблокирован" : "Слот разблокирован"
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

    private async Task<IActionResult> RunAsync(Func<Task<Appointment>> action, string message)
    {
        try
        {
            var appointment = await action();
            return new JsonResult(new
            {
                ok = true,
                id = appointment.Id,
                status = appointment.StatusCss,
                statusText = appointment.StatusText,
                message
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
