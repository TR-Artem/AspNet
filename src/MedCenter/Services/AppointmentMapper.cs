using MedCenter.Dtos;
using MedCenter.Models;

namespace MedCenter.Services;

/// <summary>Преобразование сущностей в DTO. Entity-модели наружу не отдаются.</summary>
public static class AppointmentMapper
{
    public static AppointmentDtoV1 ToV1(Appointment appointment)
    {
        var slot = appointment.TimeSlot;
        return new AppointmentDtoV1
        {
            Id = appointment.Id,
            TimeSlotId = appointment.TimeSlotId,
            DoctorName = slot.DoctorProfile.User.FullName,
            SpecialtyName = slot.DoctorProfile.Specialties
                .Select(ds => ds.Specialty.Name)
                .FirstOrDefault() ?? string.Empty,
            StartAt = slot.StartAt,
            EndAt = slot.EndAt,
            Status = appointment.Status.ToString(),
            Complaint = appointment.Complaint,
            CreatedAt = appointment.CreatedAt
        };
    }

    public static AppointmentDtoV2 ToV2(Appointment appointment)
    {
        var v1 = ToV1(appointment);
        var slot = appointment.TimeSlot;

        return new AppointmentDtoV2
        {
            Id = v1.Id,
            TimeSlotId = v1.TimeSlotId,
            DoctorName = v1.DoctorName,
            SpecialtyName = v1.SpecialtyName,
            StartAt = v1.StartAt,
            EndAt = v1.EndAt,
            Status = v1.Status,
            Complaint = v1.Complaint,
            CreatedAt = v1.CreatedAt,
            RoomNumber = slot.Room?.Number ?? string.Empty,
            DurationMinutes = (int)(slot.EndAt - slot.StartAt).TotalMinutes,
            TotalPrice = appointment.Services.Sum(s => s.UnitPrice * s.Quantity),
            Services = appointment.Services.Select(s => new AppointmentServiceDto
            {
                MedicalServiceId = s.MedicalServiceId,
                Name = s.MedicalService.Name,
                Quantity = s.Quantity,
                UnitPrice = s.UnitPrice
            }).ToList()
        };
    }
}
