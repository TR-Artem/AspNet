using MedCenter.Data;
using MedCenter.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages.Doctors;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? SpecialtyId { get; set; }

    public List<Specialty> Specialties { get; private set; } = new();
    public List<DoctorProfile> Doctors { get; private set; } = new();

    public async Task OnGetAsync()
    {
        Specialties = await _db.Specialties
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .ToListAsync();

        var query = _db.DoctorProfiles
            .AsNoTracking()
            .Include(d => d.User)
            .Include(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .Where(d => d.IsActive);

        if (SpecialtyId is > 0)
        {
            query = query.Where(d => d.Specialties.Any(ds => ds.SpecialtyId == SpecialtyId));
        }

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var term = Q.Trim();
            query = query.Where(d =>
                d.User.FullName.Contains(term) ||
                d.Specialties.Any(ds => ds.Specialty.Name.Contains(term)));
        }

        Doctors = await query
            .OrderBy(d => d.User.FullName)
            .ToListAsync();
    }
}
