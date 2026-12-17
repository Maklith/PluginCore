using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace PluginCore;

/// <summary>Desktop coordinates and window bounds use virtual desktop pixels.</summary>
public interface IDesktopControl
{
    Point GetMousePosition();
    IReadOnlyList<ScreenCaptureInfo> GetScreens();
    nint GetForegroundWindow();
    bool WindowExists(nint handle);
    Rect GetWindowBounds(nint handle);
    void MoveWindow(nint handle, int x, int y);
    void ResizeWindow(nint handle, int width, int height);
    void MaximizeWindow(nint handle);
    void MinimizeWindow(nint handle);
    void RestoreWindow(nint handle);
    /// <summary>Request a normal close. The target may cancel the request.</summary>
    void CloseWindow(nint handle);

    /// <summary>Default playback endpoint volume, from 0 to 100 inclusive.</summary>
    int MasterVolume { get; set; }
    bool Muted { get; set; }
    void LockWorkstation();

    /// <summary>Recycle a single file. Never fall back to permanent deletion.</summary>
    Task RecycleFileAsync(string path, CancellationToken ct);
}
