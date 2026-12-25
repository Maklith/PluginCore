using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace PluginCore.Notifications;

/// <summary>
/// Renders non-blocking L2 window-level feedback banners inside an owning window.
/// </summary>
public sealed partial class WindowFeedbackHost : UserControl
{
    private const int MaxVisibleBanners = 3;
    private static readonly ConditionalWeakTable<Window, WindowFeedbackHost> Hosts = new();

    private readonly ObservableCollection<WindowFeedbackItem> _items = [];
    private readonly Dictionary<Guid, DispatcherTimer> _timers = [];
    private Window? _owner;

    public WindowFeedbackHost()
    {
        InitializeComponent();
        BannerItemsControl.ItemsSource = _items;
    }

    public int ActiveCount => _items.Count;

    public static bool TryGetHost(Window owner, [NotNullWhen(true)] out WindowFeedbackHost? host)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return Hosts.TryGetValue(owner, out host);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            _owner = window;
            Hosts.AddOrUpdate(window, this);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner is not null)
        {
            if (Hosts.TryGetValue(_owner, out var current) && ReferenceEquals(current, this))
            {
                Hosts.Remove(_owner);
            }

            _owner = null;
        }

        Clear();
        base.OnDetachedFromVisualTree(e);
    }

    public void Show(NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Show(message));
            return;
        }

        while (_items.Count >= MaxVisibleBanners)
        {
            Dismiss(_items[0].Id);
        }

        var id = Guid.NewGuid();
        var clickAction = message.OnClick is { } onClick
            ? () =>
            {
                try
                {
                    onClick.Invoke();
                }
                catch (Exception ex)
                {
                    Kitopia.Logger?.Error(ex, "Window feedback click callback failed, id={NotificationId}", id);
                }

                if (message.DismissOnClick)
                {
                    Dismiss(id);
                }
            }
            : (Action?)null;

        var actions = new List<WindowFeedbackAction>(message.Actions.Count);
        foreach (var action in message.Actions)
        {
            var snapshot = action;
            actions.Add(new WindowFeedbackAction(snapshot.Label, snapshot.IsPrimary, () =>
            {
                try
                {
                    snapshot.Callback?.Invoke();
                }
                catch (Exception ex)
                {
                    Kitopia.Logger?.Error(ex, "Window feedback action failed, id={NotificationId}", id);
                }

                if (snapshot.DismissOnClick)
                {
                    Dismiss(id);
                }
            }));
        }

        _items.Add(new WindowFeedbackItem(id, message, actions, () => Dismiss(id), clickAction));
        UpdateHitTestVisibility();

        if (message.Duration is { } delay && delay > TimeSpan.Zero)
        {
            var timer = new DispatcherTimer(delay, DispatcherPriority.Background, (_, _) => Dismiss(id));
            _timers[id] = timer;
            timer.Start();
        }
    }

    public void Dismiss(Guid id)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Dismiss(id));
            return;
        }

        if (_timers.Remove(id, out var timer))
        {
            timer.Stop();
        }

        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i].Id != id) continue;
            var removed = _items[i];
            _items.RemoveAt(i);
            UpdateHitTestVisibility();
            InvokeDismiss(removed);
            return;
        }
    }

    public void Clear()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(Clear);
            return;
        }

        foreach (var timer in _timers.Values)
        {
            timer.Stop();
        }

        _timers.Clear();
        var removed = _items.Count == 0 ? [] : new WindowFeedbackItem[_items.Count];
        if (_items.Count > 0)
        {
            _items.CopyTo(removed, 0);
        }

        _items.Clear();
        UpdateHitTestVisibility();

        foreach (var item in removed)
        {
            InvokeDismiss(item);
        }
    }

    private static void InvokeDismiss(WindowFeedbackItem item)
    {
        try
        {
            item.OnDismiss?.Invoke();
        }
        catch (Exception ex)
        {
            Kitopia.Logger?.Error(ex, "Window feedback dismiss callback failed, id={NotificationId}", item.Id);
        }
    }

    private void OnBannerPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: WindowFeedbackItem item } ||
            !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.Source is Button ||
            e.Source is Visual visual && visual.FindAncestorOfType<Button>() is not null)
        {
            return;
        }

        if (item.ClickCommand?.CanExecute(null) == true)
        {
            item.ClickCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void UpdateHitTestVisibility()
    {
        IsHitTestVisible = _items.Count > 0;
    }
}

internal sealed class WindowFeedbackItem(
    Guid id,
    NotificationMessage message,
    IReadOnlyList<WindowFeedbackAction> actions,
    Action dismissAction,
    Action? clickAction)
{
    public Guid Id { get; } = id;

    public string Title { get; } = message.Title;

    public string Body { get; } = message.Body;

    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);

    public bool HasBody => !string.IsNullOrWhiteSpace(Body);

    public bool IsDismissible { get; } = message.IsDismissible;

    public bool IsInfo { get; } = message.Severity == NotificationSeverity.Info;

    public bool IsSuccess { get; } = message.Severity == NotificationSeverity.Success;

    public bool IsWarning { get; } = message.Severity == NotificationSeverity.Warning;

    public bool IsError { get; } = message.Severity == NotificationSeverity.Error;

    public IReadOnlyList<WindowFeedbackAction> Actions { get; } = actions;

    public bool HasActions => Actions.Count > 0;

    public Action? OnDismiss { get; } = message.OnDismiss;

    public IRelayCommand DismissCommand { get; } = new RelayCommand(dismissAction);

    public IRelayCommand? ClickCommand { get; } = clickAction is null ? null : new RelayCommand(clickAction);
}

internal sealed class WindowFeedbackAction(string label, bool isPrimary, Action execute)
{
    public string Label { get; } = label;

    public bool IsPrimary { get; } = isPrimary;

    public IRelayCommand Command { get; } = new RelayCommand(execute);
}
