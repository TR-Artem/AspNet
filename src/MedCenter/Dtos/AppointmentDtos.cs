using System.ComponentModel.DataAnnotations;
using MedCenter.Models;

namespace MedCenter.Dtos;

// ── v1 ──────────────────────────────────────────────────────────────────────

public class AppointmentDtoV1
{
    public int Id { get; set; }
    public int TimeSlotId { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public string SpecialtyName { get; set; } = string.Empty;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Complaint { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateAppointmentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Укажите корректный TimeSlotId")]
    public int TimeSlotId { get; set; }

    [StringLength(1000, ErrorMessage = "Жалоба не должна превышать 1000 символов")]
    public string? Complaint { get; set; }
}

public class UpdateAppointmentRequest
{
    [StringLength(1000, ErrorMessage = "Жалоба не должна превышать 1000 символов")]
    public string? Complaint { get; set; }

    /// <summary>Новый статус. Пациент может только отменить запись.</summary>
    public AppointmentStatus? Status { get; set; }
}

// ── v2 ──────────────────────────────────────────────────────────────────────

/// <summary>
/// Контракт v2: добавлены кабинет, состав услуг и итоговая стоимость.
/// Это осмысленное изменение контракта по сравнению с v1.
/// </summary>
public class AppointmentDtoV2 : AppointmentDtoV1
{
    public string RoomNumber { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public decimal TotalPrice { get; set; }
    public List<AppointmentServiceDto> Services { get; set; } = new();
}

public class AppointmentServiceDto
{
    public int MedicalServiceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class CreateAppointmentV2Request : CreateAppointmentRequest
{
    public List<int> ServiceIds { get; set; } = new();
}
