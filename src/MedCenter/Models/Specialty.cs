using System.ComponentModel.DataAnnotations;

namespace MedCenter.Models;

/// <summary>Справочник медицинских специальностей.</summary>
public class Specialty
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public ICollection<DoctorSpecialty> Doctors { get; set; } = new List<DoctorSpecialty>();
}
