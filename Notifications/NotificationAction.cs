using System;

namespace PluginCore.Notifications;

public sealed class NotificationAction
{
    public required string Label { get; init; }

    public Action? Callback { get; init; }

    public bool DismissOnClick { get; init; } = true;

    public bool IsPrimary { get; init; }
}
