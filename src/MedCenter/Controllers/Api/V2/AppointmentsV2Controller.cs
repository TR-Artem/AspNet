using System.Security.Claims;
using MedCenter.Data;
using MedCenter.Dtos;
using MedCenter.Models;
using MedCenter.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Controllers.Api.V2;

/// <summary>
/// REST API v2. Отличие от v1: в ответ добавлены кабинет, длительность,
/// состав услуг и итоговая стоимость; при создании можно передать ServiceIds.
/// </summary>
[ApiController]
[Route("api/v2/appointments")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[IgnoreAntiforgeryToken]
[Produces("application/json")]
public class AppointmentsV2Controller : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AppointmentManager _manager;

    public AppointmentsV2Controller(AppDbContext db, AppointmentManager manager)
    {
        _db = db;
        _manager = manager;
    }

    private string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("В токене нет идентификатора пользователя");

    private bool IsAdmin => User.IsInRole("Admin");

    private IQueryable<Appointment> Query() => _db.Appointments
        .AsNoTracking()
        .Include(a => a.Patient)
        .Include(a => a.TimeSlot).ThenInclude(t => t.Room)
        .Include(a => a.TimeSlot).ThenInclude(t => t.DoctorProfile).ThenInclude(d => d.User)
        .Include(a => a.TimeSlot).ThenInclude(t => t.DoctorProfile).ThenInclude(d => d.Specialties).ThenInclude(ds => ds.Specialty)
        .Include(a => a.Services).ThenInclude(s => s.MedicalService);

    /// <summary>Список записей с расширенным контрактом v2.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<AppointmentDtoV2>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<AppointmentDtoV2>>> GetAll(
        [FromQuery] AppointmentStatus? status)
    {
        var query = Query();
        if (!IsAdmin)
        {
            var userId = CurrentUserId;
            query = query.Where(a => a.PatientId == userId);
        }

        if (status is not null)
        {
            query = query.Where(a => a.Status == status);
        }

        var items = await query.OrderByDescending(a => a.CreatedAt).ToListAsync();
        return Ok(items.Select(AppointmentMapper.ToV2));
    }

    /// <summary>Запись по идентификатору (контракт v2).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(AppointmentDtoV2), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentDtoV2>> GetById(int id)
    {
        var appointment = await Query().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Запись не найдена");
        }

        if (!IsAdmin && appointment.PatientId != CurrentUserId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Это чужая запись");
        }

        return Ok(AppointmentMapper.ToV2(appointment));
    }

    /// <summary>Создание записи с услугами. PatientId берётся из JWT.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(AppointmentDtoV2), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AppointmentDtoV2>> Create([FromBody] CreateAppointmentV2Request request)
    {
        try
        {
            var appointment = await _manager.CreateAsync(
                CurrentUserId, request.TimeSlotId, request.Complaint, request.ServiceIds);

            var created = await Query().FirstAsync(a => a.Id == appointment.Id);
            return CreatedAtAction(nameof(GetById), new { id = created.Id },
                AppointmentMapper.ToV2(created));
        }
        catch (AppointmentOperationException ex)
        {
            return Problem(statusCode: ex.StatusCode, title: ex.Message);
        }
    }

    /// <summary>Обновление записи (контракт v2).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(AppointmentDtoV2), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentDtoV2>> Update(
        int id, [FromBody] UpdateAppointmentRequest request)
    {
        Appointment appointment;
        try
        {
            appointment = await _manager.LoadAsync(id);
        }
        catch (AppointmentOperationException ex)
        {
            return Problem(statusCode: ex.StatusCode, title: ex.Message);
        }

        if (!IsAdmin && appointment.PatientId != CurrentUserId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Это чужая запись");
        }

        if (!IsAdmin && request.Status is not null && request.Status != AppointmentStatus.Cancelled)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "Пациент может только отменить запись");
        }

        try
        {
            if (request.Complaint is not null && appointment.IsActive)
            {
                appointment.Complaint = request.Complaint;
                await _db.SaveChangesAsync();
            }

            if (request.Status is { } status)
            {
                appointment = status switch
                {
                    AppointmentStatus.Cancelled =>
                        await _manager.CancelAsync(id, CurrentUserId, IsAdmin),
                    AppointmentStatus.Confirmed =>
                        await _manager.ConfirmAsync(id, CurrentUserId, IsAdmin),
                    AppointmentStatus.Completed =>
                        await _manager.MarkAttendanceAsync(id, CurrentUserId, IsAdmin, attended: true),
                    AppointmentStatus.NoShow =>
                        await _manager.MarkAttendanceAsync(id, CurrentUserId, IsAdmin, attended: false),
                    _ => appointment
                };
            }
        }
        catch (AppointmentOperationException ex)
        {
            return Problem(statusCode: ex.StatusCode, title: ex.Message);
        }

        var updated = await Query().FirstAsync(a => a.Id == id);
        return Ok(AppointmentMapper.ToV2(updated));
    }

    /// <summary>Удаление записи с каскадным удалением услуг.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var appointment = await _db.Appointments
            .Include(a => a.Services)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Запись не найдена");
        }

        if (!IsAdmin && appointment.PatientId != CurrentUserId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Это чужая запись");
        }

        var slot = await _db.TimeSlots.FindAsync(appointment.TimeSlotId);
        if (slot is not null)
        {
            slot.IsBooked = false;
        }

        _db.Appointments.Remove(appointment);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
