using System.Security.Claims;
using MedCenter.Data;
using MedCenter.Dtos;
using MedCenter.Models;
using MedCenter.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Controllers.Api.V1;

/// <summary>
/// REST API v1: полный CRUD для записей на приём.
/// Все методы защищены JWT, обычный пользователь видит только свои записи.
/// </summary>
[ApiController]
[Route("api/v1/appointments")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[IgnoreAntiforgeryToken]
[Produces("application/json")]
public class AppointmentsV1Controller : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AppointmentManager _manager;

    public AppointmentsV1Controller(AppDbContext db, AppointmentManager manager)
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

    /// <summary>Список записей: администратор видит все, пациент — только свои.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<AppointmentDtoV1>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<AppointmentDtoV1>>> GetAll(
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
        return Ok(items.Select(AppointmentMapper.ToV1));
    }

    /// <summary>Запись по идентификатору.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(AppointmentDtoV1), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentDtoV1>> GetById(int id)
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

        return Ok(AppointmentMapper.ToV1(appointment));
    }

    /// <summary>
    /// Создание записи. Пациент берётся из claims JWT, а не из тела запроса.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(AppointmentDtoV1), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AppointmentDtoV1>> Create([FromBody] CreateAppointmentRequest request)
    {
        try
        {
            var appointment = await _manager.CreateAsync(
                CurrentUserId, request.TimeSlotId, request.Complaint);

            var created = await Query().FirstAsync(a => a.Id == appointment.Id);
            return CreatedAtAction(nameof(GetById), new { id = created.Id },
                AppointmentMapper.ToV1(created));
        }
        catch (AppointmentOperationException ex)
        {
            return Problem(statusCode: ex.StatusCode, title: ex.Message);
        }
    }

    /// <summary>Обновление записи. Пациент может изменить жалобу и отменить запись.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(AppointmentDtoV1), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentDtoV1>> Update(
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
        return Ok(AppointmentMapper.ToV1(updated));
    }

    /// <summary>Удаление записи. Связанные услуги удаляются каскадно.</summary>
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

        if (appointment.TimeSlotId > 0)
        {
            var slot = await _db.TimeSlots.FindAsync(appointment.TimeSlotId);
            if (slot is not null)
            {
                slot.IsBooked = false;
            }
        }

        _db.Appointments.Remove(appointment);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
