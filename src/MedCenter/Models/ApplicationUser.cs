using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace MedCenter.Models;

/// <summary>
/// Пользователь приложения. Расширяет стандартный IdentityUser
/// дополнительными полями (ФИО, телефон, дата регистрации).
/// </summary>
public class ApplicationUser : IdentityUser
{
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? Phone { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DoctorProfile? DoctorProfile { get; set; }

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
