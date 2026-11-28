using System.Text.Json;

namespace AgenticUiDemo.Web.State;

public enum ActivityStepState
{
    Pending,
    Active,
    Done,
}

public sealed record ActivityStep(string Label, ActivityStepState State);

/// <summary>Concise operational activity: a title plus ordered steps. Never carries model reasoning.</summary>
public sealed record AgentActivity(string Title, IReadOnlyList<ActivityStep> Steps)
{
    public const string ActivityType = "support_activity";

    private const int MaxSteps = 12;
    private const int MaxLabelLength = 120;

    /// <summary>Parses <c>{"title": "...", "steps": [{"label": "...", "state": "done|active|pending"}]}</c>; anything else yields null.</summary>
    public static AgentActivity? TryParse(JsonElement? content)
    {
        if (content is not { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty("steps", out var steps)
            || steps.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var title = root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? Clip(t.GetString()) : null;
        var parsed = new List<ActivityStep>();
        foreach (var step in steps.EnumerateArray().Take(MaxSteps))
        {
            if (step.ValueKind != JsonValueKind.Object
                || !step.TryGetProperty("label", out var label)
                || label.ValueKind != JsonValueKind.String
                || Clip(label.GetString()) is not { Length: > 0 } text)
            {
                continue;
            }

            var state = step.TryGetProperty("state", out var s) && s.ValueKind == JsonValueKind.String
                && Enum.TryParse<ActivityStepState>(s.GetString(), ignoreCase: true, out var value)
                ? value
                : ActivityStepState.Pending;
            parsed.Add(new ActivityStep(text, state));
        }

        return parsed.Count == 0 ? null : new AgentActivity(title is { Length: > 0 } ? title : "Working on it", parsed);
    }

    private static string? Clip(string? value)
    {
        var trimmed = value?.Trim();
        return trimmed is { Length: > MaxLabelLength } ? trimmed[..MaxLabelLength] : trimmed;
    }
}
