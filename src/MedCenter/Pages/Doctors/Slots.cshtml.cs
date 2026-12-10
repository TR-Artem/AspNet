using MedCenter.Data;
using MedCenter.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages.Doctors;

public class SlotsModel : PageModel
{
    private readonly AppDbContext _db;

    public SlotsModel(AppDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public int DoctorId { get; set; }

    public DoctorProfile? Doctor { get; private set; }
    public List<TimeSlot> Slots { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(int doctorId)
    {
        DoctorId = doctorId;

        Doctor = await _db.DoctorProfiles
            .AsNoTracking()
            .Include(d => d.User)
            .Include(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .FirstOrDefaultAsync(d => d.Id == doctorId && d.IsActive);

        if (Doctor is null)
        {
            return NotFound();
        }

        var now = DateTime.Now;
        Slots = await _db.TimeSlots
            .AsNoTracking()
            .Include(t => t.Room)
            .Where(t => t.DoctorProfileId == doctorId
                        && !t.IsBooked
                        && !t.IsBlocked
                        && t.StartAt > now)
            .OrderBy(t => t.StartAt)
            .ToListAsync();

        return Page();
    }
}
