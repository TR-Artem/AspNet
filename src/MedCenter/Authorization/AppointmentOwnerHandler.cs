using MedCenter.Models;
using Microsoft.AspNetCore.Authorization;

namespace MedCenter.Authorization;

/// <summary>Требование: пользователь владеет записью (или является администратором).</summary>
public class AppointmentOwnerRequirement : IAuthorizationRequirement
{
}

/// <summary>
/// Resource-based авторизация: решение принимается по конкретной сущности Appointment,
/// загруженной из базы. Владелец — PatientId из claims, админ может всё.
/// </summary>
public class AppointmentOwnerHandler : AuthorizationHandler<AppointmentOwnerRequirement, Appointment>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AppointmentOwnerRequirement requirement,
        Appointment resource)
    {
        if (context.User.IsInRole("Admin"))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(userId) && resource.PatientId == userId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
