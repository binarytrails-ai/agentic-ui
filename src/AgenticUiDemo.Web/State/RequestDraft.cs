using System.Text.Json;
using System.Text.Json.Serialization;
using AgenticUiDemo.Contracts;
using Microsoft.AspNetCore.Components.AI;

namespace AgenticUiDemo.Web.State;

/// <summary>Reads the proposed request out of the arguments of a <c>submit_support_request</c> approval.</summary>
public static class RequestDraft
{
    public const string SupersededReason = "Superseded by a new user message.";

    public const string EditedReason = "The user edited the request.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Returns the draft the approval would submit, or null when the arguments do not contain a readable request.</summary>
    public static SupportRequestState? TryRead(IDictionary<string, object?>? arguments)
    {
        if (arguments is null || !arguments.TryGetValue("request", out var raw) || raw is null)
        {
            return null;
        }

        try
        {
            var element = raw is JsonElement e ? e : JsonSerializer.SerializeToElement(raw, Json);
            if (element.ValueKind != JsonValueKind.Object || element.Deserialize<SupportRequestDraft>(Json) is not { } draft)
            {
                return null;
            }

            return new SupportRequestState
            {
                Title = draft.Title,
                AffectedService = draft.AffectedService,
                Category = draft.Category,
                Severity = draft.Severity,
                AffectedScope = draft.AffectedScope,
                Location = draft.Location,
                Description = draft.Description,
                CriticalJustification = draft.CriticalJustification,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Fields whose value differs between two drafts.</summary>
    public static IReadOnlyList<string> ChangedFields(SupportRequestState? previous, SupportRequestState current) =>
        previous is null
            ? []
            : SupportFieldNames.All.Where(f => !string.Equals(Normalize(SupportStateMerger.GetValue(previous, f)), Normalize(SupportStateMerger.GetValue(current, f)), StringComparison.Ordinal)).ToList();

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
}

/// <summary>
/// Per-panel record of request-draft approvals: the draft cards seen so far (for change highlighting)
/// and the approval currently waiting for the user.
/// </summary>
public sealed class DraftApprovalTracker
{
    private readonly List<(string Id, SupportRequestState Draft)> _drafts = [];

    private FunctionApprovalBlock? _pending;

    private readonly Dictionary<string, TaskCompletionSource<object?>> _results = [];

    private TaskCompletionSource<object?> ResultSource(string callId)
    {
        if (!_results.TryGetValue(callId, out var source))
        {
            _results[callId] = source = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        return source;
    }

    /// <summary>Completes when the tool result for the call arrives, or with null when the run ends without one.</summary>
    public Task<object?> WaitForResultAsync(string callId) => ResultSource(callId).Task;

    public void ReportResult(string callId, object? result) => ResultSource(callId).TrySetResult(result);

    /// <summary>The run finished; approvals still waiting for a result will not get one.</summary>
    public void RunSettled()
    {
        foreach (var source in _results.Values)
        {
            source.TrySetResult(null);
        }
    }

    /// <summary>Registers a draft card once and returns the draft that came before it, if any.</summary>
    public SupportRequestState? Register(string id, SupportRequestState draft)
    {
        var index = _drafts.FindIndex(d => d.Id == id);
        if (index < 0)
        {
            _drafts.Add((id, draft));
            index = _drafts.Count - 1;
        }

        return index == 0 ? null : _drafts[index - 1].Draft;
    }

    private readonly HashSet<string> _openQuestions = [];

    /// <summary>The request_missing_information UI action the run is waiting on, if any.</summary>
    public UIActionBlock? PendingQuestion { get; private set; }

    public void SetPendingQuestion(UIActionBlock block) => PendingQuestion = block;

    /// <summary>True while the run waits for the user to answer a question card.</summary>
    public bool HasPendingQuestion => PendingQuestion is { IsComplete: false, Result: null };

    /// <summary>Raised when a pending approval or an open missing-information card appears or goes away.</summary>
    public event Action? Changed;

    public void SetPending(FunctionApprovalBlock block)
    {
        _pending = block;
        Changed?.Invoke();
    }

    public bool HasPending => _pending is { Status: ApprovalStatus.Pending };

    /// <summary>True while a missing-information card is waiting for the user's answers.</summary>
    public bool HasOpenQuestions => _openQuestions.Count > 0;

    public void OpenQuestion(string id)
    {
        if (_openQuestions.Add(id))
        {
            Changed?.Invoke();
        }
    }

    public void CloseQuestion(string id)
    {
        if (_openQuestions.Remove(id))
        {
            Changed?.Invoke();
        }
    }

    /// <summary>Rejects the waiting approval so the conversation can accept a new message; returns whether one was waiting.</summary>
    public bool SupersedePending()
    {
        if (_pending is not { Status: ApprovalStatus.Pending } block)
        {
            return false;
        }

        block.Reject(RequestDraft.SupersededReason);
        Changed?.Invoke();
        return true;
    }
}
