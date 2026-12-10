namespace MedCenter.Models;

/// <summary>Конкретный временной слот приёма.</summary>
public class TimeSlot
{
    public int Id { get; set; }

    public int ScheduleId { get; set; }

    public Schedule Schedule { get; set; } = null!;

    public int DoctorProfileId { get; set; }

    public DoctorProfile DoctorProfile { get; set; } = null!;

    public int? RoomId { get; set; }

    public Room? Room { get; set; }

    public DateTime StartAt { get; set; }

    public DateTime EndAt { get; set; }

    public bool IsBooked { get; set; }

    public bool IsBlocked { get; set; }

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
