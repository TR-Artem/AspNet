using System.ComponentModel.DataAnnotations;

namespace MedCenter.Models;

public enum AppointmentStatus
{
    Booked = 0,
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3,
    NoShow = 4
}

/// <summary>Запись пациента на приём.</summary>
public class Appointment
{
    public int Id { get; set; }

    public string PatientId { get; set; } = string.Empty;

    public ApplicationUser Patient { get; set; } = null!;

    public int TimeSlotId { get; set; }

    public TimeSlot TimeSlot { get; set; } = null!;

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Booked;

    [MaxLength(1000)]
    public string? Complaint { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<AppointmentService> Services { get; set; } = new List<AppointmentService>();

    public string StatusText => Status switch
    {
        AppointmentStatus.Booked => "Забронировано",
        AppointmentStatus.Confirmed => "Подтверждено",
        AppointmentStatus.Cancelled => "Отменено",
        AppointmentStatus.Completed => "Завершено",
        AppointmentStatus.NoShow => "Неявка",
        _ => "Неизвестно"
    };

    public string StatusCss => Status switch
    {
        AppointmentStatus.Booked => "booked",
        AppointmentStatus.Confirmed => "confirmed",
        AppointmentStatus.Cancelled => "cancelled",
        AppointmentStatus.Completed => "completed",
        AppointmentStatus.NoShow => "noshow",
        _ => "booked"
    };

    public bool IsActive => Status is AppointmentStatus.Booked or AppointmentStatus.Confirmed;
}
