using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace PluginCore;

public enum StartupAction
{
    None,
    RepeatStartup,
    
    // Path Operations
    IndexAdd,
    IndexRemove,
    IndexCheck,
    
    PinAdd,
    PinRemove,
    PinCheck,
    
    // Plugin Operations
    PluginAdd,
    PluginRemove,
    PluginCheck,
    
    DownloadPlugin,
    
    FileLocksmith,

    LanFileShare,

    Login,

    DownloadScenario,

    ImageCompression,

    VideoCompression,

    BatchRename
}

public class StartupResult
{
    public StartupAction Action { get; set; }
    public string? ActionId { get; set; }
    public string Value { get; set; } = string.Empty;
    public List<string> Values { get; set; } = new();
    public Dictionary<string, string> Extras { get; set; } = new();
}

public static class StartupArgumentManager
{
    // Plugins register on enable and remove their callbacks on disable.
    public static ConcurrentDictionary<StartupAction, Func<IReadOnlyList<string>, Task>> Handlers { get; } = new();

    public static StartupResult Parse(string[]? args)
    {
        if (args == null || args.Length == 0)
        {
            return new StartupResult { Action = StartupAction.RepeatStartup };
        }

        // Check for URL Protocol
        if (args.Length == 1 && args[0].StartsWith("kitopiaurl://", StringComparison.OrdinalIgnoreCase))
        {
            return ParseUrl(args[0]);
        }

        var result = new StartupResult();
        var actionArg = args.FirstOrDefault(e => e.StartsWith("-action:", StringComparison.OrdinalIgnoreCase));
        var actionIdArg = args.FirstOrDefault(e => e.StartsWith("-action-id:", StringComparison.OrdinalIgnoreCase));
        var valueArgIndex = Array.FindIndex(args, e => e.StartsWith("-value:", StringComparison.OrdinalIgnoreCase));
        var parsedValues = ParseValues(args, valueArgIndex);

        if (!string.IsNullOrEmpty(actionIdArg))
        {
            result.ActionId = actionIdArg.Substring("-action-id:".Length).Trim().Trim('"');
            result.Values = parsedValues;
            result.Value = parsedValues.FirstOrDefault() ?? string.Empty;
        }
        else if (!string.IsNullOrEmpty(actionArg))
        {
            var actionStr = actionArg.Substring("-action:".Length);
            if (Enum.TryParse(actionStr, true, out StartupAction action))
            {
                result.Action = action;
                result.Values = parsedValues;
                result.Value = parsedValues.FirstOrDefault() ?? string.Empty;
            }
        }
        else
        {
            // Try to detect legacy URL passed as a regular argument string if "kitopiaurl://" wasn't at the very start (e.g. wrapped in quotes or handled differently by OS)
            // But usually the check above covers it.
            // If we have random args but no action, it's None or RepeatStartup? 
            // Default to None if args exist but unknown.
            result.Action = StartupAction.None;
        }

        return result;
    }

    private static List<string> ParseValues(IReadOnlyList<string> args, int valueArgIndex)
    {
        if (valueArgIndex < 0 || valueArgIndex >= args.Count)
        {
            return [];
        }

        var values = new List<string>();

        for (var i = valueArgIndex; i < args.Count; i++)
        {
            var token = args[i];
            if (string.IsNullOrWhiteSpace(token))
            {
                continue;
            }

            if (i == valueArgIndex)
            {
                token = token.Substring("-value:".Length);
            }
            else if (token.StartsWith("-", StringComparison.Ordinal))
            {
                break;
            }

            token = NormalizeValueToken(token);
            if (token is null)
            {
                continue;
            }

            values.Add(token);
        }

        return values
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string? NormalizeValueToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var normalized = token.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }

        if (string.Equals(normalized, "{all}", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "%*", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "{0}", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "%1", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return normalized;
    }

    private static StartupResult ParseUrl(string url)
    {
        var result = new StartupResult();
        if (string.IsNullOrWhiteSpace(url)) return result;

        var content = url.Trim();
        const string scheme = "kitopiaurl://";
        if (content.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
        {
            content = content.Substring(scheme.Length);
        }
        else if (content.StartsWith("kitopiaurl:", StringComparison.OrdinalIgnoreCase))
        {
            content = content.Substring("kitopiaurl:".Length);
        }
        content = content.Trim().Trim('/');

        // Extract path/prefix if present before '?'
        var qIdx = content.IndexOf('?');
        string? queryPart;
        if (qIdx >= 0)
        {
            var prefix = content.Substring(0, qIdx).Trim().Trim('/');
            queryPart = content.Substring(qIdx + 1).Trim().Trim('/');
            if (!string.IsNullOrEmpty(prefix))
            {
                if (Enum.TryParse(prefix, true, out StartupAction prefixAct))
                {
                    result.Action = prefixAct;
                }
                else
                {
                    ParseSegmentIntoResult(prefix, result);
                }
            }
        }
        else
        {
            queryPart = content.Trim().Trim('/');
        }

        if (!string.IsNullOrEmpty(queryPart))
        {
            var parts = queryPart.Split(new[] { ';', '&' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                ParseSegmentIntoResult(part, result);
            }
        }

        if (result.Extras.TryGetValue("code", out var code) && string.IsNullOrWhiteSpace(result.Value))
        {
            result.Value = code;
        }
        else if (result.Extras.TryGetValue("token", out var token) && string.IsNullOrWhiteSpace(result.Value))
        {
            result.Value = token;
        }

        // Legacy Inference
        if (result.Action == StartupAction.None)
        {
            if (result.Extras.ContainsKey("pluginId") && result.Extras.ContainsKey("pluginVersionInt"))
            {
                result.Action = StartupAction.DownloadPlugin;
            }
            else if (result.Extras.Count > 0) 
            {
                // If we have data but no action, assume we just pass it along (maybe for simple open?)
                // Or map to RepeatStartup with data?
                // Let's leave as None, but Extras are populated.
            }
        }

        if (result.Values.Count == 0 && !string.IsNullOrWhiteSpace(result.Value))
        {
            result.Values.Add(result.Value);
        }

        return result;
    }

    private static void ParseSegmentIntoResult(string segment, StartupResult result)
    {
        var kv = segment.Split('=', 2);
        if (kv.Length != 2)
        {
            if (Enum.TryParse(segment.Trim().Trim('/'), true, out StartupAction act))
            {
                result.Action = act;
            }
            return;
        }

        var key = kv[0].Trim();
        var val = Uri.UnescapeDataString(kv[1].Trim());

        if (key.Equals("action", StringComparison.OrdinalIgnoreCase))
        {
            val = val.Trim().Trim('/');
            if (Enum.TryParse(val, true, out StartupAction act)) result.Action = act;
        }
        else if (key.Equals("value", StringComparison.OrdinalIgnoreCase))
        {
            result.Value = val;
            result.Values = UnpackValues(val).ToList();
        }
        else if (key.Equals("values", StringComparison.OrdinalIgnoreCase))
        {
            result.Values = UnpackValues(val).ToList();
            result.Value = result.Values.FirstOrDefault() ?? string.Empty;
        }
        else if (key.Equals("code", StringComparison.OrdinalIgnoreCase) ||
                 key.Equals("token", StringComparison.OrdinalIgnoreCase))
        {
            val = val.TrimEnd('/');
            if (result.Action == StartupAction.None)
            {
                result.Action = StartupAction.Login;
            }
        }
        else if (key.Equals("state", StringComparison.OrdinalIgnoreCase))
        {
            val = val.TrimEnd('/');
        }

        result.Extras[key] = val;
    }

    public static string GenerateCmd(StartupAction action, string value)
    {
        return $"-action:{action} -value:\"{value}\"";
    }

    public static string GenerateActionCmd(string actionId, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        return $"-action-id:{actionId} -value:\"{value}\"";
    }

    public static string GenerateUrl(StartupAction action, string value)
    {
        return $"kitopiaurl://action={action};value={value}";
    }

    public static string PackValues(IEnumerable<string> values)
    {
        var normalized = values
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v.Trim().Trim('"'))
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return JsonSerializer.Serialize(normalized);
    }

    public static IReadOnlyList<string> UnpackValues(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var trimmed = value.Trim();

        if (trimmed.StartsWith("[", StringComparison.Ordinal))
        {
            try
            {
                var values = JsonSerializer.Deserialize<List<string>>(trimmed);
                if (values != null)
                {
                    return values
                        .Where(v => !string.IsNullOrWhiteSpace(v))
                        .Select(v => v.Trim().Trim('"'))
                        .Where(v => !string.IsNullOrWhiteSpace(v))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
            }
            catch
            {
            }
        }

        return [trimmed.Trim('"')];
    }
}
