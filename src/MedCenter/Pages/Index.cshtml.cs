using MedCenter.Data;
using MedCenter.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db)
    {
        _db = db;
    }

    public int DoctorsCount { get; private set; }
    public int SpecialtiesCount { get; private set; }
    public int FreeSlotsCount { get; private set; }
    public int AppointmentsCount { get; private set; }
    public List<DoctorProfile> Doctors { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var now = DateTime.Now;

        DoctorsCount = await _db.DoctorProfiles.CountAsync(d => d.IsActive);
        SpecialtiesCount = await _db.Specialties.CountAsync(s => s.IsActive);
        FreeSlotsCount = await _db.TimeSlots.CountAsync(t =>
            !t.IsBooked && !t.IsBlocked && t.StartAt > now);
        AppointmentsCount = await _db.Appointments.CountAsync();

        Doctors = await _db.DoctorProfiles
            .AsNoTracking()
            .Include(d => d.User)
            .Include(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .Where(d => d.IsActive)
            .OrderBy(d => d.Id)
            .Take(3)
            .ToListAsync();
    }
}
