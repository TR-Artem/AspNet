using System.ComponentModel.DataAnnotations;

namespace MedCenter.Models;

/// <summary>Медицинская услуга с ценой (decimal(10,2) настраивается через Fluent API).</summary>
public class MedicalService
{
    public int Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<AppointmentService> Appointments { get; set; } = new List<AppointmentService>();
}
