using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace PluginCore;

[Flags]
public enum ActionSurface
{
    None = 0,
    Home = 1,
    Search = 2,
    QuickMenu = 4,
    Explorer = 8,
    Scenario = 16,
    ScreenCapture = 32
}

public enum ActionInputType
{
    Text,
    Files,
    Image,
    ScreenCapture,
    Window,
    SearchItem,
    Value
}

public enum ActionOrigin
{
    Home,
    Search,
    QuickMenu,
    Explorer,
    Scenario,
    ScreenCapture,
    HotKey,
    Startup
}

public sealed record ActionInputDefinition(
    string Name,
    ActionInputType Type,
    bool Required = false,
    bool Multiple = false,
    bool RequestIfMissing = false);

public sealed class ActionDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Category { get; init; }
    public required int IconSymbol { get; init; }
    public required int Order { get; init; }
    public ActionSurface Surfaces { get; init; }
    public IReadOnlyList<ActionInputDefinition> Inputs { get; init; } = Array.Empty<ActionInputDefinition>();
    public string IconGlyph => char.ConvertFromUtf32(IconSymbol);
}

public sealed class ActionContext
{
    private static readonly IReadOnlyDictionary<string, object?> EmptyValues =
        new Dictionary<string, object?>();
    private readonly Func<string, bool>? _queryMatcher;

    public ActionContext(
        ActionOrigin origin,
        IReadOnlyDictionary<string, object?>? values = null,
        string? query = null)
        : this(origin, values, query, null)
    {
    }

    public ActionContext(
        ActionOrigin origin,
        IReadOnlyDictionary<string, object?>? values,
        string? query,
        Func<string, bool>? queryMatcher)
    {
        Origin = origin;
        Values = values ?? EmptyValues;
        Query = query;
        _queryMatcher = queryMatcher;
    }

    public ActionOrigin Origin { get; }
    public IReadOnlyDictionary<string, object?> Values { get; }
    public string? Query { get; }

    public object? GetValue(string name) => Values.TryGetValue(name, out var value) ? value : null;

    public T? GetValue<T>(string name) => GetValue(name) is T value ? value : default;

    public bool MatchesQuery(string value)
    {
        var query = Query;
        return !string.IsNullOrWhiteSpace(query) && !string.IsNullOrEmpty(value) &&
               (_queryMatcher?.Invoke(value) ?? value.Contains(query, StringComparison.OrdinalIgnoreCase));
    }
}

public readonly record struct ActionAvailability(bool IsAvailable, string? Reason = null)
{
    public static ActionAvailability Available { get; } = new(true);
    public static ActionAvailability Unavailable(string? reason = null) => new(false, reason);
}

public sealed record ActionSuggestion(
    string DisplayName,
    IReadOnlyDictionary<string, object?>? Values = null,
    string? Description = null,
    int? IconSymbol = null,
    bool ShowAsMiniApp = true,
    string? OnlyKey = null,
    FileType FileType = FileType.自定义,
    Func<SearchViewItem, Avalonia.Media.Imaging.Bitmap?>? GetIconAction = null);

public interface IAction
{
    ActionDefinition Definition { get; }

    ActionAvailability GetAvailability(ActionContext context) => ActionAvailability.Available;

    IEnumerable<ActionSuggestion> GetSuggestions(ActionContext context) => Array.Empty<ActionSuggestion>();

    ValueTask ExecuteAsync(ActionContext context, CancellationToken cancellationToken = default);
}

public interface IActionRegistry
{
    event EventHandler? ActionsChanged;

    IReadOnlyList<IAction> GetActions(ActionSurface surface = ActionSurface.None);

    IAction? Find(string actionId);

    IDisposable Register(IAction action);

    bool Unregister(string actionId);

    ValueTask ExecuteAsync(
        string actionId,
        ActionContext context,
        CancellationToken cancellationToken = default);
}
