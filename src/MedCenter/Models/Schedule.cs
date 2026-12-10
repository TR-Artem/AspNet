namespace MedCenter.Models;

/// <summary>Рабочий день врача. Из расписания генерируются слоты приёма.</summary>
public class Schedule
{
    public int Id { get; set; }

    public int DoctorProfileId { get; set; }

    public DoctorProfile DoctorProfile { get; set; } = null!;

    public int? RoomId { get; set; }

    public Room? Room { get; set; }

    /// <summary>Дата приёма (время — 00:00).</summary>
    public DateTime Date { get; set; }

    public TimeSpan StartTime { get; set; }

    public TimeSpan EndTime { get; set; }

    public int SlotDurationMinutes { get; set; } = 30;

    public ICollection<TimeSlot> Slots { get; set; } = new List<TimeSlot>();
}
