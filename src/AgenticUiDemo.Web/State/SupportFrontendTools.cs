using System.ComponentModel;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.Web.State;

public sealed record ToolResult(bool Success, string Message, string? Field = null);

/// <summary>The result of request_missing_information: the user's answers from the in-chat card, sent back as the tool result.</summary>
public sealed record MissingInformationResult(bool Success, string Message, IReadOnlyList<MissingInformationAnswer> Answers);

/// <summary>
/// The two bounded frontend tools. The agent proposes the full request in submit_support_request, so there is no
/// form-update tool. Arguments are validated deterministically here; the model never supplies markup, and tool calls
/// render inline in the transcript as frontend-owned components.
/// request_missing_information is a UI action: the run pauses on its card, and the user's answers are its result,
/// so the interaction needs no chat message.
/// </summary>
public sealed class SupportFrontendTools(SupportToolSurface surface)
{
    public const string RequestInfoTool = "request_missing_information";
    public const string NotificationTool = "show_notification";

    public const int MaxTextLength = 500;

    public static IReadOnlyList<string> ToolNames { get; } = [RequestInfoTool, NotificationTool];

    /// <summary>Tools invoked automatically when the model calls them.</summary>
    public IReadOnlyList<AIFunction> CreateFunctions() =>
    [
        AIFunctionFactory.Create(ShowNotification, NotificationTool, "Show a short notification. variant is information, warning, success or error."),
    ];

    /// <summary>Tools that run in the UI (<c>UIAgentOptions.RegisterUIAction</c>): the run waits until the card invokes them.</summary>
    public IReadOnlyList<AIFunction> CreateUIActions() =>
    [
        AIFunctionFactory.Create(RequestMissingInformation, RequestInfoTool,
            "Ask the user 1-3 questions in one in-chat card. Each question is {field, question, controlType}; controlType is radio or select for severity, affectedScope, affectedService and category, and shortText or longText for free-text fields. The client owns the options. The result contains the user's answers."),
    ];

    /// <summary>
    /// Runs when the card invokes the UI action. The transcript renders the card from the same tool-call arguments;
    /// the result carries the answers the card provided through <see cref="SupportToolSurface.ProvideAnswers"/>.
    /// </summary>
    public MissingInformationResult RequestMissingInformation(
        [Description("Short heading for the card, plain text.")] string? heading,
        [Description("1-3 questions: {field, question, controlType}. controlType is radio, select, shortText or longText.")] IReadOnlyList<MissingInformationQuestionInput>? questions)
    {
        if (!MissingInformationPrompt.TryCreate(heading, questions, out _, out var error))
        {
            return new MissingInformationResult(false, error, []);
        }

        return surface.TakeAnswers() is { } answers
            ? new MissingInformationResult(true, $"The user answered: {answers.Message}", answers.Answers)
            : new MissingInformationResult(false, "The user did not answer these questions.", []);
    }

    public ToolResult ShowNotification(
        [Description("information, warning, success or error.")] string variant,
        [Description("Plain text message.")] string message)
    {
        if (!Enum.TryParse<NotificationVariant>(variant?.Trim(), ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed) || int.TryParse(variant, out _))
        {
            return new ToolResult(false, "Unsupported notification variant.");
        }

        if (string.IsNullOrWhiteSpace(message) || message.Length > MaxTextLength)
        {
            return new ToolResult(false, "A message of up to 500 characters is required.");
        }

        surface.Notify(new SupportNotification(parsed, message.Trim()));
        return new ToolResult(true, "Notification shown.");
    }
}
