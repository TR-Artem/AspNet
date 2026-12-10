using System.ComponentModel.DataAnnotations;
using MedCenter.Data;
using MedCenter.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Pages.Admin;

[Authorize(Roles = "Admin")]
public class ScheduleModel : PageModel
{
    private readonly AppDbContext _db;

    public ScheduleModel(AppDbContext db)
    {
        _db = db;
    }

    public class CreateScheduleInput
    {
        [Range(1, int.MaxValue, ErrorMessage = "Выберите врача")]
        [Display(Name = "Врач")]
        public int DoctorProfileId { get; set; }

        [Display(Name = "Кабинет")]
        public int? RoomId { get; set; }

        [Required(ErrorMessage = "Укажите дату")]
        [DataType(DataType.Date)]
        [Display(Name = "Дата")]
        public DateTime Date { get; set; } = DateTime.Today.AddDays(1);

        [Required(ErrorMessage = "Укажите время начала")]
        [DataType(DataType.Time)]
        [Display(Name = "Начало")]
        public TimeSpan StartTime { get; set; } = new(9, 0, 0);

        [Required(ErrorMessage = "Укажите время окончания")]
        [DataType(DataType.Time)]
        [Display(Name = "Окончание")]
        public TimeSpan EndTime { get; set; } = new(13, 0, 0);

        [Range(15, 120, ErrorMessage = "Длительность слота: 15–120 минут")]
        [Display(Name = "Длительность слота, мин")]
        public int SlotDurationMinutes { get; set; } = 30;
    }

    [BindProperty]
    public CreateScheduleInput Input { get; set; } = new();

    public List<DoctorProfile> Doctors { get; private set; } = new();
    public List<Room> Rooms { get; private set; } = new();
    public List<Schedule> Schedules { get; private set; } = new();

    public async Task OnGetAsync()
    {
        await LoadAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Input.EndTime <= Input.StartTime)
        {
            ModelState.AddModelError("Input.EndTime", "Время окончания должно быть позже начала");
        }

        var date = Input.Date.Date;
        if (date < DateTime.Today)
        {
            ModelState.AddModelError("Input.Date", "Нельзя создать расписание на прошедшую дату");
        }

        if (await _db.Schedules.AnyAsync(s =>
                s.DoctorProfileId == Input.DoctorProfileId && s.Date == date))
        {
            ModelState.AddModelError("Input.Date", "У этого врача уже есть расписание на выбранную дату");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        var schedule = new Schedule
        {
            DoctorProfileId = Input.DoctorProfileId,
            RoomId = Input.RoomId,
            Date = date,
            StartTime = Input.StartTime,
            EndTime = Input.EndTime,
            SlotDurationMinutes = Input.SlotDurationMinutes
        };

        _db.Schedules.Add(schedule);
        await _db.SaveChangesAsync();

        var cursor = date + Input.StartTime;
        var end = date + Input.EndTime;
        var created = 0;

        while (cursor + TimeSpan.FromMinutes(Input.SlotDurationMinutes) <= end)
        {
            _db.TimeSlots.Add(new TimeSlot
            {
                ScheduleId = schedule.Id,
                DoctorProfileId = schedule.DoctorProfileId,
                RoomId = schedule.RoomId,
                StartAt = cursor,
                EndAt = cursor.AddMinutes(Input.SlotDurationMinutes)
            });
            cursor = cursor.AddMinutes(Input.SlotDurationMinutes);
            created++;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Расписание создано, сгенерировано слотов: {created}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var schedule = await _db.Schedules
            .Include(s => s.Slots)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (schedule is null)
        {
            return NotFound();
        }

        if (schedule.Slots.Any(s => s.IsBooked))
        {
            TempData["Error"] = "Нельзя удалить расписание: на слоты уже есть записи.";
            return RedirectToPage();
        }

        _db.Schedules.Remove(schedule);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Расписание удалено.";
        return RedirectToPage();
    }

    private async Task LoadAsync()
    {
        Doctors = await _db.DoctorProfiles
            .AsNoTracking()
            .Include(d => d.User)
            .Include(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .Where(d => d.IsActive)
            .OrderBy(d => d.User.FullName)
            .ToListAsync();

        Rooms = await _db.Rooms
            .AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.Number)
            .ToListAsync();

        var until = DateTime.Today.AddDays(14);
        Schedules = await _db.Schedules
            .AsNoTracking()
            .Include(s => s.DoctorProfile).ThenInclude(d => d.User)
            .Include(s => s.Room)
            .Include(s => s.Slots)
            .Where(s => s.Date >= DateTime.Today && s.Date <= until)
            // SQLite не умеет сортировать TimeSpan: порядок внутри дня задаёт Id
            .OrderBy(s => s.Date)
            .ThenBy(s => s.Id)
            .ToListAsync();
    }
}
