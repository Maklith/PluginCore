using System;
using System.Collections.Generic;

namespace PluginCore.Notifications;

public sealed class NotificationMessage
{
    public required string Title { get; init; }

    public required string Body { get; init; }

    public NotificationSeverity Severity { get; init; } = NotificationSeverity.Info;

    public TimeSpan? Duration { get; init; } = TimeSpan.FromSeconds(4);

    public bool IsDismissible { get; init; } = true;

    public IReadOnlyList<NotificationAction> Actions { get; init; } = Array.Empty<NotificationAction>();

    public Action? OnClick { get; init; }

    public Action? OnDismiss { get; init; }

    public bool DismissOnClick { get; init; } = true;

    public static TimeSpan GetDefaultDuration(NotificationSeverity severity) =>
        severity is NotificationSeverity.Warning or NotificationSeverity.Error
            ? TimeSpan.FromSeconds(6)
            : TimeSpan.FromSeconds(4);

    public static TimeSpan? GetActionableDuration(NotificationSeverity severity, bool hasAction) =>
        hasAction && severity is NotificationSeverity.Warning or NotificationSeverity.Error
            ? null
            : GetDefaultDuration(severity);
}
