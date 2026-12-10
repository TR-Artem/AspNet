using MedCenter.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Services;

/// <summary>Ошибка бизнес-операции с HTTP-статусом для API и страниц.</summary>
public class AppointmentOperationException : Exception
{
    public int StatusCode { get; }

    public AppointmentOperationException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

/// <summary>
/// Бизнес-логика работы с записями. Вызывается из Razor Pages и REST API,
/// после изменения состояния отправляет события через IHubContext (SignalR).
/// </summary>
public class AppointmentManager
{
    private readonly Data.AppDbContext _db;
    private readonly Microsoft.AspNetCore.SignalR.IHubContext<Hubs.NotificationHub> _hub;
    private readonly ILogger<AppointmentManager> _logger;

    public AppointmentManager(
        Data.AppDbContext db,
        Microsoft.AspNetCore.SignalR.IHubContext<Hubs.NotificationHub> hub,
        ILogger<AppointmentManager> logger)
    {
        _db = db;
        _hub = hub;
        _logger = logger;
    }

    public async Task<Appointment> CreateAsync(
        string patientId, int slotId, string? complaint, IReadOnlyCollection<int>? serviceIds = null)
    {
        var slot = await _db.TimeSlots
            .Include(s => s.DoctorProfile).ThenInclude(d => d.User)
            .Include(s => s.DoctorProfile).ThenInclude(d => d.Specialties).ThenInclude(ds => ds.Specialty)
            .Include(s => s.Room)
            .FirstOrDefaultAsync(s => s.Id == slotId)
            ?? throw new AppointmentOperationException(404, "Слот не найден");

        if (slot.IsBooked || slot.IsBlocked)
        {
            throw new AppointmentOperationException(400, "Слот уже занят или заблокирован врачом");
        }

        if (slot.StartAt <= DateTime.Now)
        {
            throw new AppointmentOperationException(400, "Нельзя записаться на прошедшее время");
        }

        var patient = await _db.Users.FindAsync(patientId)
                      ?? throw new AppointmentOperationException(401, "Пользователь не найден");

        var alreadyBooked = await _db.Appointments.AnyAsync(a =>
            a.TimeSlotId == slotId &&
            a.PatientId == patientId &&
            (a.Status == AppointmentStatus.Booked || a.Status == AppointmentStatus.Confirmed));

        if (alreadyBooked)
        {
            throw new AppointmentOperationException(400, "Вы уже записаны на этот слот");
        }

        slot.IsBooked = true;

        var appointment = new Appointment
        {
            PatientId = patientId,
            TimeSlotId = slot.Id,
            Complaint = string.IsNullOrWhiteSpace(complaint) ? null : complaint.Trim(),
            Status = AppointmentStatus.Booked,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        if (serviceIds is { Count: > 0 })
        {
            var ids = serviceIds.Distinct().ToArray();
            var services = await _db.MedicalServices
                .Where(m => ids.Contains(m.Id) && m.IsActive)
                .ToListAsync();

            if (services.Count != ids.Length)
            {
                throw new AppointmentOperationException(
                    400, "Одна или несколько выбранных услуг не найдены");
            }

            foreach (var service in services)
            {
                appointment.Services.Add(new AppointmentService
                {
                    MedicalServiceId = service.Id,
                    Quantity = 1,
                    UnitPrice = service.Price
                });
            }
        }

        _db.Appointments.Add(appointment);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Параллельный запрос успел занять слот: сработал уникальный индекс
            // на активную запись (IX_Appointments_ActiveSlot).
            _logger.LogWarning(ex, "Конфликт бронирования слота {SlotId}", slotId);
            throw new AppointmentOperationException(
                400, "Этот слот только что заняли. Выберите другое время");
        }

        _logger.LogInformation(
            "Создана запись {AppointmentId}: пациент {PatientId}, слот {SlotId}",
            appointment.Id, patientId, slotId);

        var payload = new
        {
            id = appointment.Id,
            patientName = patient.FullName,
            doctorName = slot.DoctorProfile.User.FullName,
            date = slot.StartAt.ToString("dd.MM.yyyy"),
            time = slot.StartAt.ToString("HH:mm"),
            status = appointment.StatusCss,
            statusText = appointment.StatusText,
            message = $"Новая запись: {patient.FullName} — {slot.StartAt:dd.MM.yyyy HH:mm}"
        };

        await _hub.Clients.Group("role:Admin").SendAsync("AppointmentCreated", payload);
        // Только лечащему врачу, а не всем врачам клиники
        await _hub.Clients.Group($"user:{slot.DoctorProfile.UserId}").SendAsync("AppointmentCreated", payload);
        await _hub.Clients.Group($"user:{patientId}").SendAsync("AppointmentCreated", payload);

        return appointment;
    }

    public async Task<Appointment> CancelAsync(int appointmentId, string userId, bool isAdmin)
    {
        var appointment = await LoadAsync(appointmentId);
        EnsureCanManage(appointment, userId, isAdmin);

        if (!appointment.IsActive)
        {
            throw new AppointmentOperationException(400, "Запись уже отменена или завершена");
        }

        if (!isAdmin && appointment.TimeSlot.StartAt <= DateTime.Now)
        {
            throw new AppointmentOperationException(400, "Нельзя отменить прошедшую запись");
        }

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.UpdatedAt = DateTime.UtcNow;
        appointment.TimeSlot.IsBooked = false;
        await _db.SaveChangesAsync();

        await NotifyStatusAsync(appointment, "Запись отменена");
        return appointment;
    }

    public async Task<Appointment> ConfirmAsync(int appointmentId, string userId, bool isAdmin)
    {
        var appointment = await LoadAsync(appointmentId);
        EnsureCanManage(appointment, userId, isAdmin, requireOwner: false);

        if (appointment.Status is AppointmentStatus.Cancelled
            or AppointmentStatus.Completed
            or AppointmentStatus.NoShow)
        {
            throw new AppointmentOperationException(
                400, "Нельзя подтвердить отменённую или завершённую запись");
        }

        appointment.Status = AppointmentStatus.Confirmed;
        appointment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await NotifyStatusAsync(appointment, "Запись подтверждена");
        return appointment;
    }

    public async Task<Appointment> MarkAttendanceAsync(
        int appointmentId, string userId, bool isAdmin, bool attended)
    {
        var appointment = await LoadAsync(appointmentId);
        EnsureCanManage(appointment, userId, isAdmin, requireOwner: false);

        if (appointment.Status == AppointmentStatus.Cancelled)
        {
            throw new AppointmentOperationException(
                400, "Нельзя отметить явку по отменённой записи");
        }

        if (appointment.TimeSlot.StartAt.Date > DateTime.Today)
        {
            throw new AppointmentOperationException(
                400, "Явку можно отметить только в день приёма");
        }

        appointment.Status = attended ? AppointmentStatus.Completed : AppointmentStatus.NoShow;
        appointment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await NotifyStatusAsync(
            appointment, attended ? "Пациент явился" : "Отмечена неявка пациента");
        return appointment;
    }

    public async Task<TimeSlot> ToggleSlotBlockAsync(int slotId, string userId, bool isAdmin)
    {
        var slot = await _db.TimeSlots
            .Include(s => s.DoctorProfile).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(s => s.Id == slotId)
            ?? throw new AppointmentOperationException(404, "Слот не найден");

        if (!isAdmin && slot.DoctorProfile.UserId != userId)
        {
            throw new AppointmentOperationException(403, "Можно блокировать только свои слоты");
        }

        if (slot.IsBooked)
        {
            throw new AppointmentOperationException(400, "Нельзя блокировать занятый слот");
        }

        if (slot.StartAt <= DateTime.Now)
        {
            throw new AppointmentOperationException(400, "Нельзя блокировать прошедший слот");
        }

        slot.IsBlocked = !slot.IsBlocked;
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Слот {SlotId} {State} врачом {DoctorId}",
            slotId, slot.IsBlocked ? "заблокирован" : "разблокирован", slot.DoctorProfileId);

        await _hub.Clients.Group("role:Admin").SendAsync("SlotBlocked", new
        {
            slotId = slot.Id,
            isBlocked = slot.IsBlocked,
            message = slot.IsBlocked ? "Слот заблокирован врачом" : "Слот снова доступен"
        });
        await _hub.Clients.Group($"user:{slot.DoctorProfile.UserId}").SendAsync("SlotBlocked", new
        {
            slotId = slot.Id,
            isBlocked = slot.IsBlocked,
            message = slot.IsBlocked ? "Слот заблокирован" : "Слот разблокирован"
        });

        return slot;
    }

    public async Task<Appointment> LoadAsync(int appointmentId)
    {
        return await _db.Appointments
            .Include(a => a.Patient)
            .Include(a => a.TimeSlot).ThenInclude(t => t.Room)
            .Include(a => a.TimeSlot).ThenInclude(t => t.DoctorProfile).ThenInclude(d => d.User)
            .Include(a => a.Services).ThenInclude(s => s.MedicalService)
            .FirstOrDefaultAsync(a => a.Id == appointmentId)
            ?? throw new AppointmentOperationException(404, "Запись не найдена");
    }

    private static void EnsureCanManage(
        Appointment appointment, string userId, bool isAdmin, bool requireOwner = true)
    {
        if (isAdmin)
        {
            return;
        }

        if (requireOwner && appointment.PatientId != userId)
        {
            throw new AppointmentOperationException(403, "Это чужая запись");
        }

        if (!requireOwner && appointment.TimeSlot.DoctorProfile.UserId != userId)
        {
            throw new AppointmentOperationException(403, "Это запись другого врача");
        }
    }

    private async Task NotifyStatusAsync(Appointment appointment, string message)
    {
        var payload = new
        {
            id = appointment.Id,
            status = appointment.StatusCss,
            statusText = appointment.StatusText,
            patientName = appointment.Patient.FullName,
            doctorName = appointment.TimeSlot.DoctorProfile.User.FullName,
            message
        };

        await _hub.Clients.Group($"user:{appointment.PatientId}").SendAsync("AppointmentStatusChanged", payload);
        await _hub.Clients.Group($"user:{appointment.TimeSlot.DoctorProfile.UserId}").SendAsync("AppointmentStatusChanged", payload);
        await _hub.Clients.Group("role:Admin").SendAsync("AppointmentStatusChanged", payload);
    }
}
