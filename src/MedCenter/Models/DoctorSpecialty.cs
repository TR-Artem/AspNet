namespace MedCenter.Models;

/// <summary>
/// Связующая таблица M:N «врач — специальность».
/// Первичный ключ составной: (DoctorProfileId, SpecialtyId).
/// </summary>
public class DoctorSpecialty
{
    public int DoctorProfileId { get; set; }

    public DoctorProfile DoctorProfile { get; set; } = null!;

    public int SpecialtyId { get; set; }

    public Specialty Specialty { get; set; } = null!;
}
