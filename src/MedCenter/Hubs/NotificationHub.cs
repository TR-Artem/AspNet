using MedCenter.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace MedCenter.Hubs;

/// <summary>
/// Хаб уведомлений в реальном времени. Доступен только авторизованным
/// пользователям (атрибут [Authorize]), клиенты распределяются по группам:
/// user:{id}, role:Admin, role:Doctor.
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
    private readonly PresenceTracker _presence;
    private readonly ILogger<NotificationHub> _logger;

    public NotificationHub(PresenceTracker presence, ILogger<NotificationHub> logger)
    {
        _presence = presence;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        if (string.IsNullOrEmpty(userId))
        {
            Context.Abort();
            return;
        }

        var online = _presence.Add(userId, Context.ConnectionId);
        await AddToGroupsAsync(userId);

        _logger.LogInformation(
            "SignalR: подключился {User} ({ConnectionId}), онлайн: {Online}",
            Context.User?.Identity?.Name, Context.ConnectionId, online);

        await Clients.All.SendAsync("PresenceChanged", new { online });
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;
        if (string.IsNullOrEmpty(userId))
        {
            await base.OnDisconnectedAsync(exception);
            return;
        }

        var online = _presence.Remove(userId, Context.ConnectionId);
        _logger.LogInformation(
            "SignalR: отключился {User} ({ConnectionId}), онлайн: {Online}",
            Context.User?.Identity?.Name, Context.ConnectionId, online);

        await Clients.All.SendAsync("PresenceChanged", new { online });
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Клиент вызывает метод после автоматического переподключения:
    /// новое соединение не наследует старые группы, поэтому вступаем заново.
    /// </summary>
    public async Task RejoinGroups()
    {
        var userId = Context.UserIdentifier;
        if (!string.IsNullOrEmpty(userId))
        {
            await AddToGroupsAsync(userId);
        }
    }

    public Task<int> GetOnlineCount() => Task.FromResult(_presence.OnlineCount);

    private async Task AddToGroupsAsync(string userId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");

        if (Context.User?.IsInRole("Admin") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "role:Admin");
        }

        if (Context.User?.IsInRole("Doctor") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "role:Doctor");
        }
    }
}
