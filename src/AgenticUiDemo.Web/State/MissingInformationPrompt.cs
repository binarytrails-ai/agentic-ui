using System.Text.Json;
using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;

namespace AgenticUiDemo.Web.State;

public enum MissingInformationControl
{
    Radio,
    Select,
    ShortText,
    LongText,
}

public sealed record ChoiceOption(string Value, string Label);

/// <summary>A question as the model supplies it; validated into <see cref="MissingInformationQuestion"/>.</summary>
public sealed record MissingInformationQuestionInput(string Field, string Question, string ControlType);

public sealed record MissingInformationQuestion(
    string Field,
    string Question,
    MissingInformationControl Control,
    IReadOnlyList<ChoiceOption> Options);

public sealed record MissingInformationAnswer(string Field, string Value);

/// <summary>The answers from a completed card and a plain-text summary of them (returned to the agent as the tool result).</summary>
public sealed record MissingInformationAnswers(IReadOnlyList<MissingInformationAnswer> Answers, string Message);

public sealed record MissingInformationPrompt(string? Heading, IReadOnlyList<MissingInformationQuestion> Questions)
{
    public const int MaxQuestions = 3;
    public const int MaxTextLength = 500;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Validates model-supplied input. Options always come from <see cref="SupportFormOptions"/>.</summary>
    public static bool TryCreate(
        string? heading,
        IReadOnlyList<MissingInformationQuestionInput>? questions,
        out MissingInformationPrompt request,
        out string error)
    {
        request = new MissingInformationPrompt(null, []);
        if (questions is null || questions.Count is < 1 or > MaxQuestions)
        {
            error = "Between 1 and 3 questions are required.";
            return false;
        }

        if (heading is { Length: > MaxTextLength })
        {
            error = "The heading is too long.";
            return false;
        }

        var validated = new List<MissingInformationQuestion>();
        foreach (var input in questions)
        {
            if (input is null || !SupportFieldNames.TryNormalize(input.Field, out var field))
            {
                error = "Unknown field.";
                return false;
            }

            if (!TryParseControl(input.ControlType, out var control))
            {
                error = "Unsupported control type.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(input.Question) || input.Question.Length > MaxTextLength)
            {
                error = "Each question needs text of up to 500 characters.";
                return false;
            }

            if (validated.Any(q => q.Field == field))
            {
                error = "Each field can only be asked once.";
                return false;
            }

            var trusted = SupportFormOptions.ConversationalOptionsFor(field);
            var isChoice = control is MissingInformationControl.Radio or MissingInformationControl.Select;
            if (isChoice != (trusted is not null))
            {
                error = isChoice ? "This field has no predefined options." : "This field only accepts its predefined options.";
                return false;
            }

            validated.Add(new MissingInformationQuestion(field, input.Question.Trim(), control, trusted ?? []));
        }

        request = new MissingInformationPrompt(string.IsNullOrWhiteSpace(heading) ? null : heading.Trim(), validated);
        error = string.Empty;
        return true;
    }

    /// <summary>Rebuilds the request from raw tool-call arguments; null when they do not validate.</summary>
    public static MissingInformationPrompt? TryFromArguments(IDictionary<string, object?>? arguments)
    {
        if (arguments is null)
        {
            return null;
        }

        try
        {
            var element = JsonSerializer.SerializeToElement(arguments, Json);
            var heading = element.TryGetProperty("heading", out var h) && h.ValueKind == JsonValueKind.String ? h.GetString() : null;
            var questions = element.TryGetProperty("questions", out var q)
                ? q.Deserialize<List<MissingInformationQuestionInput>>(Json)
                : null;
            return TryCreate(heading, questions, out var request, out _) ? request : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryParseControl(string? value, out MissingInformationControl control)
    {
        control = default;
        var key = (value ?? string.Empty).Replace("_", "").Replace("-", "").Replace(" ", "");
        foreach (var candidate in Enum.GetValues<MissingInformationControl>())
        {
            if (string.Equals(candidate.ToString(), key, StringComparison.OrdinalIgnoreCase))
            {
                control = candidate;
                return true;
            }
        }

        return false;
    }
}
