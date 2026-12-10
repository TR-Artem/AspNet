using MedCenter.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Data;

/// <summary>
/// Наполнение базы тестовыми данными. Seed находится в коде (не в миграции)
/// и идемпотентен: повторный запуск не создаёт дубликатов.
/// </summary>
public static class DbSeeder
{
    public const string AdminEmail = "admin@medcenter.local";
    public const string AdminPassword = "Admin123!";

    public const string DoctorEmail = "doctor@medcenter.local";
    public const string DoctorPassword = "Doctor123!";

    public const string PatientEmail = "patient@medcenter.local";
    public const string PatientPassword = "Patient123!";

    public static readonly string[] Roles = { "Admin", "Doctor", "Patient" };

    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Seed-админ создаётся всегда и не дублируется
        var admin = await EnsureUserAsync(
            userManager, AdminEmail, AdminPassword, "Ольга Хитёва", "+7 (999) 100-00-01", "Admin");
        _ = admin;

        if (await db.Specialties.AnyAsync())
        {
            return;
        }

        // ── Справочники ─────────────────────────────────────────────────────
        var specialties = new[]
        {
            new Specialty { Name = "Кардиология", Description = "Диагностика и лечение сердечно-сосудистых заболеваний" },
            new Specialty { Name = "Терапия", Description = "Общая терапевтическая помощь и профилактика" },
            new Specialty { Name = "Неврология", Description = "Заболевания нервной системы" },
            new Specialty { Name = "Дерматология", Description = "Кожа, волосы и ногти" },
            new Specialty { Name = "Педиатрия", Description = "Медицинская помощь детям" }
        };
        db.Specialties.AddRange(specialties);

        var rooms = new[]
        {
            new Room { Number = "101", Name = "Кардиология", Floor = 1 },
            new Room { Number = "102", Name = "Терапия", Floor = 1 },
            new Room { Number = "201", Name = "Неврология", Floor = 2 },
            new Room { Number = "202", Name = "Дерматология", Floor = 2 }
        };
        db.Rooms.AddRange(rooms);

        var medicalServices = new[]
        {
            new MedicalService { Name = "Первичный приём врача", Price = 2500.00m },
            new MedicalService { Name = "Повторный приём", Price = 1800.00m },
            new MedicalService { Name = "ЭКГ", Price = 900.00m },
            new MedicalService { Name = "УЗИ", Price = 2200.00m }
        };
        db.MedicalServices.AddRange(medicalServices);
        await db.SaveChangesAsync();

        // ── Врачи ───────────────────────────────────────────────────────────
        var doctorsData = new[]
        {
            new { Email = DoctorEmail, Password = DoctorPassword, Name = "Иван Кардиов", Exp = 15, Bio = "Кардиолог высшей категории, стаж 15 лет.", Specs = new[] { "Кардиология", "Терапия" } },
            new { Email = "doctor2@medcenter.local", Password = DoctorPassword, Name = "Мария Неврова", Exp = 9, Bio = "Невролог, специалист по головным болям.", Specs = new[] { "Неврология" } },
            new { Email = "doctor3@medcenter.local", Password = DoctorPassword, Name = "Алексей Дерматов", Exp = 7, Bio = "Дерматолог, эстетическая и лечебная дерматология.", Specs = new[] { "Дерматология" } }
        };

        var doctorProfiles = new List<DoctorProfile>();
        foreach (var data in doctorsData)
        {
            var user = await EnsureUserAsync(
                userManager, data.Email, data.Password, data.Name, null, "Doctor");
            var profile = new DoctorProfile
            {
                UserId = user.Id,
                Bio = data.Bio,
                ExperienceYears = data.Exp,
                IsActive = true
            };
            db.DoctorProfiles.Add(profile);
            await db.SaveChangesAsync();

            foreach (var specName in data.Specs)
            {
                var spec = specialties.First(s => s.Name == specName);
                db.DoctorSpecialties.Add(new DoctorSpecialty
                {
                    DoctorProfileId = profile.Id,
                    SpecialtyId = spec.Id
                });
            }

            doctorProfiles.Add(profile);
        }

        // ── Пациенты ────────────────────────────────────────────────────────
        var patient = await EnsureUserAsync(
            userManager, PatientEmail, PatientPassword, "Пётр Пациентов", "+7 (999) 200-00-02", "Patient");
        var patient2 = await EnsureUserAsync(
            userManager, "patient2@medcenter.local", PatientPassword, "Анна Здоровьева", "+7 (999) 200-00-03", "Patient");
        await db.SaveChangesAsync();

        // ── Расписание на 6 дней вперёд (кроме воскресенья) ────────────────
        var today = DateTime.Today;
        var schedules = new List<Schedule>();
        foreach (var doctor in doctorProfiles)
        {
            for (var offset = 0; offset < 7; offset++)
            {
                var date = today.AddDays(offset);
                if (date.DayOfWeek == DayOfWeek.Sunday)
                {
                    continue;
                }

                var room = rooms[(doctor.Id + offset) % rooms.Length];
                var schedule = new Schedule
                {
                    DoctorProfileId = doctor.Id,
                    RoomId = room.Id,
                    Date = date,
                    StartTime = new TimeSpan(9, 0, 0),
                    EndTime = new TimeSpan(13, 0, 0),
                    SlotDurationMinutes = 30
                };
                db.Schedules.Add(schedule);
                schedules.Add(schedule);
            }
        }
        await db.SaveChangesAsync();

        // Генерация слотов
        foreach (var schedule in schedules)
        {
            var cursor = schedule.Date + schedule.StartTime;
            var end = schedule.Date + schedule.EndTime;
            while (cursor + TimeSpan.FromMinutes(schedule.SlotDurationMinutes) <= end)
            {
                db.TimeSlots.Add(new TimeSlot
                {
                    ScheduleId = schedule.Id,
                    DoctorProfileId = schedule.DoctorProfileId,
                    RoomId = schedule.RoomId,
                    StartAt = cursor,
                    EndAt = cursor.AddMinutes(schedule.SlotDurationMinutes)
                });
                cursor = cursor.AddMinutes(schedule.SlotDurationMinutes);
            }
        }
        await db.SaveChangesAsync();

        // ── Демонстрационные записи ────────────────────────────────────────
        var firstDoctor = doctorProfiles[0];
        var slots = await db.TimeSlots
            .Where(t => t.DoctorProfileId == firstDoctor.Id && t.StartAt > DateTime.Now)
            .OrderBy(t => t.StartAt)
            .Take(4)
            .ToListAsync();

        if (slots.Count >= 3)
        {
            var appointment1 = new Appointment
            {
                PatientId = patient.Id,
                TimeSlotId = slots[0].Id,
                Status = AppointmentStatus.Confirmed,
                Complaint = "Периодические боли в области сердца, одышка при нагрузке.",
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedAt = DateTime.UtcNow.AddDays(-1)
            };
            var appointment2 = new Appointment
            {
                PatientId = patient.Id,
                TimeSlotId = slots[1].Id,
                Status = AppointmentStatus.Booked,
                Complaint = "Плановый осмотр, профилактика.",
                CreatedAt = DateTime.UtcNow.AddHours(-3),
                UpdatedAt = DateTime.UtcNow.AddHours(-3)
            };
            var appointment3 = new Appointment
            {
                PatientId = patient2.Id,
                TimeSlotId = slots[2].Id,
                Status = AppointmentStatus.Booked,
                Complaint = "Головные боли, нарушение сна.",
                CreatedAt = DateTime.UtcNow.AddHours(-2),
                UpdatedAt = DateTime.UtcNow.AddHours(-2)
            };

            slots[0].IsBooked = true;
            slots[1].IsBooked = true;
            slots[2].IsBooked = true;

            db.Appointments.AddRange(appointment1, appointment2, appointment3);
            await db.SaveChangesAsync();

            db.AppointmentServices.Add(new AppointmentService
            {
                AppointmentId = appointment1.Id,
                MedicalServiceId = medicalServices[0].Id,
                Quantity = 1,
                UnitPrice = medicalServices[0].Price
            });
            db.AppointmentServices.Add(new AppointmentService
            {
                AppointmentId = appointment2.Id,
                MedicalServiceId = medicalServices[2].Id,
                Quantity = 1,
                UnitPrice = medicalServices[2].Price
            });
            db.AppointmentServices.Add(new AppointmentService
            {
                AppointmentId = appointment3.Id,
                MedicalServiceId = medicalServices[1].Id,
                Quantity = 1,
                UnitPrice = medicalServices[1].Price
            });
            await db.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string fullName,
        string? phone,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                Phone = phone,
                LockoutEnabled = true
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Не удалось создать пользователя {email}: " +
                    string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}
