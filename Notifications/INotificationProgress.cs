using System;

namespace PluginCore.Notifications;

public interface INotificationProgress
{
    void Report(double? percent = null, string? body = null, string? title = null, bool? isIndeterminate = null);

    void Complete(string? body = null, string? title = null, TimeSpan? duration = null);

    void Fail(string? body = null, string? title = null, TimeSpan? duration = null);

    void Dismiss();
}
