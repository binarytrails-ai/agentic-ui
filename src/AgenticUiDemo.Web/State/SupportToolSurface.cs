namespace AgenticUiDemo.Web.State;

public enum NotificationVariant
{
    Information,
    Warning,
    Success,
    Error,
}

public sealed record SupportNotification(NotificationVariant Variant, string Message);

/// <summary>What the frontend tools asked the UI to present outside the transcript (toasts) and tool results from the stream.</summary>
public sealed class SupportToolSurface
{
    public SupportNotification? Notification { get; private set; }

    public event Action? Changed;

    private MissingInformationAnswers? _answers;

    /// <summary>
    /// Hands the user's answers to the pending request_missing_information UI action, just before the card runs it.
    /// Null means the card was skipped.
    /// </summary>
    public void ProvideAnswers(MissingInformationAnswers? answers) => _answers = answers;

    /// <summary>Returns and clears the answers set by <see cref="ProvideAnswers"/>.</summary>
    public MissingInformationAnswers? TakeAnswers()
    {
        var answers = _answers;
        _answers = null;
        return answers;
    }

    /// <summary>Raised when the agent stream carries a tool result (callId, result), for example the submit outcome.</summary>
    public event Action<string, object?>? ToolResultReceived;

    public void ReportToolResult(string callId, object? result) => ToolResultReceived?.Invoke(callId, result);

    public void Notify(SupportNotification notification) => Update(() => Notification = notification);

    public void DismissNotification() => Update(() => Notification = null);

    private void Update(Action change)
    {
        change();
        Changed?.Invoke();
    }
}
