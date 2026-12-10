using MedCenter.Data;
using MedCenter.Models;
using MedCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages.Admin;

[Authorize(Roles = "Admin")]
public class DashboardModel : AppPageModel
{
    private readonly AppDbContext _db;
    private readonly AppointmentManager _manager;

    public DashboardModel(AppDbContext db, AppointmentManager manager)
    {
        _db = db;
        _manager = manager;
    }

    public int TodayCount { get; private set; }
    public int DoctorsCount { get; private set; }
    public int RoomsCount { get; private set; }
    public int UsersCount { get; private set; }
    public int CancelledToday { get; private set; }
    public List<Appointment> TodayAppointments { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var today = DateTime.Today;

        TodayAppointments = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.Patient)
            .Include(a => a.TimeSlot).ThenInclude(t => t.Room)
            .Include(a => a.TimeSlot).ThenInclude(t => t.DoctorProfile).ThenInclude(d => d.User)
            .Where(a => a.TimeSlot.StartAt.Date == today)
            .OrderBy(a => a.TimeSlot.StartAt)
            .ToListAsync();

        TodayCount = TodayAppointments.Count(a => a.Status != AppointmentStatus.Cancelled);
        CancelledToday = TodayAppointments.Count(a => a.Status == AppointmentStatus.Cancelled);
        DoctorsCount = await _db.DoctorProfiles.CountAsync(d => d.IsActive);
        RoomsCount = await _db.Rooms.CountAsync(r => r.IsActive);
        UsersCount = await _db.Users.CountAsync();
    }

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
                message = "Запись отменена администратором"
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
