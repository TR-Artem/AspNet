using System.ComponentModel.DataAnnotations;

namespace MedCenter.Models;

/// <summary>Профиль врача, связанный с учётной записью пользователя.</summary>
public class DoctorProfile
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    [MaxLength(1000)]
    public string Bio { get; set; } = string.Empty;

    public int ExperienceYears { get; set; }

    public bool IsActive { get; set; } = true;

    // M:N через явную связующую сущность DoctorSpecialty (составной PK)
    public ICollection<DoctorSpecialty> Specialties { get; set; } = new List<DoctorSpecialty>();

    public ICollection<Schedule> Schedules { get; set; } = new List<Schedule>();

    public ICollection<TimeSlot> TimeSlots { get; set; } = new List<TimeSlot>();
}
