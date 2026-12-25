using Avalonia.Controls;

namespace PluginCore.Notifications;

/// <summary>
/// Window-level non-blocking feedback service (L2).
/// Falls back to desktop notifications (L3) when the owner window has no mounted host or is not visible.
/// </summary>
public interface IWindowFeedbackService
{
    void Show(Window owner, NotificationMessage message);

    void Clear(Window owner);
}
