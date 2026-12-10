namespace MedCenter.Models;

/// <summary>
/// Связующая таблица M:N «запись — услуга».
/// Первичный ключ составной: (AppointmentId, MedicalServiceId).
/// </summary>
public class AppointmentService
{
    public int AppointmentId { get; set; }

    public Appointment Appointment { get; set; } = null!;

    public int MedicalServiceId { get; set; }

    public MedicalService MedicalService { get; set; } = null!;

    public int Quantity { get; set; } = 1;

    public decimal UnitPrice { get; set; }
}
