using System.ComponentModel.DataAnnotations;

namespace MedCenter.Models;

/// <summary>Кабинет приёма.</summary>
public class Room
{
    public int Id { get; set; }

    [Required]
    [MaxLength(10)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public int Floor { get; set; } = 1;

    public bool IsActive { get; set; } = true;

    public ICollection<Schedule> Schedules { get; set; } = new List<Schedule>();

    public ICollection<TimeSlot> TimeSlots { get; set; } = new List<TimeSlot>();
}
