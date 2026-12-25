using System.Threading.Tasks;

namespace PluginCore.Notifications;

/// <summary>
/// Desktop-level notification service (L3).
/// </summary>
public interface INotificationService
{
    Task NotifyAsync(string title, string body, NotificationSeverity severity = NotificationSeverity.Info);

    Task NotifyAsync(NotificationMessage message);

    INotificationProgress StartProgress(string title, string body,
        NotificationSeverity severity = NotificationSeverity.Info,
        double initialPercent = 0,
        bool isIndeterminate = false);
}
