namespace AgenticUiDemo.Contracts;

public enum SupportMergeOutcome
{
    Applied,
    Unchanged,
    ProtectedByUserConfirmation,
    InvalidField,
    InvalidValue,
}

public sealed record SupportMergeChange(string Field, SupportMergeOutcome Outcome);

public sealed record SupportMergeResult(IReadOnlyList<SupportMergeChange> Changes)
{
    public IEnumerable<string> AppliedFields => Changes.Where(c => c.Outcome == SupportMergeOutcome.Applied).Select(c => c.Field);

    public bool AnyApplied => Changes.Any(c => c.Outcome == SupportMergeOutcome.Applied);
}

/// <summary>
/// Deterministic merge rules for the shared draft state. Omitted values preserve the current value,
/// user-confirmed fields are never overwritten unless the user explicitly asked for that change.
/// </summary>
public static class SupportStateMerger
{
    /// <summary>Applies agent-proposed field updates. <paramref name="explicitOverrides"/> lists fields the user explicitly asked to change.</summary>
    public static SupportMergeResult ApplyAgentUpdates(
        SupportRequestState state,
        IEnumerable<SupportFieldUpdate> updates,
        IReadOnlyCollection<string>? explicitOverrides = null)
    {
        var changes = new List<SupportMergeChange>();
        foreach (var update in updates)
        {
            if (!SupportFieldNames.TryNormalize(update.Field, out var field))
            {
                changes.Add(new SupportMergeChange(update.Field, SupportMergeOutcome.InvalidField));
                continue;
            }

            changes.Add(new SupportMergeChange(field, ApplyOne(state, field, update.Value, IsOverride(explicitOverrides, field))));
        }

        return new SupportMergeResult(changes);
    }

    /// <summary>Merges a full state snapshot from the agent; only non-empty values are considered, everything else is preserved.</summary>
    public static SupportMergeResult MergeSnapshot(
        SupportRequestState current,
        SupportRequestState incoming,
        IReadOnlyCollection<string>? explicitOverrides = null)
    {
        var updates = new List<SupportFieldUpdate>();
        foreach (var field in SupportFieldNames.All)
        {
            var raw = Read(incoming, field);
            if (raw is not null)
            {
                updates.Add(new SupportFieldUpdate(field, raw));
            }
        }

        return ApplyAgentUpdates(current, updates, explicitOverrides);
    }

    /// <summary>Records a manual edit: the field becomes user-confirmed and loses its suggestion marker.</summary>
    public static void RecordUserEdit(SupportRequestState state, string field)
    {
        if (!SupportFieldNames.IsAllowed(field))
        {
            return;
        }

        state.UserConfirmedFields.Add(field);
        state.AiSuggestedFields.Remove(field);
    }

    public static SupportRequestState Clone(SupportRequestState state) => new()
    {
        Title = state.Title,
        AffectedService = state.AffectedService,
        Category = state.Category,
        Severity = state.Severity,
        AffectedScope = state.AffectedScope,
        Location = state.Location,
        Description = state.Description,
        CriticalJustification = state.CriticalJustification,
        AiSuggestedFields = new HashSet<string>(state.AiSuggestedFields, StringComparer.Ordinal),
        UserConfirmedFields = new HashSet<string>(state.UserConfirmedFields, StringComparer.Ordinal),
        Status = state.Status,
        TicketId = state.TicketId,
        SubmittedAt = state.SubmittedAt,
    };

    /// <summary>Draft-only copy: submitted ticket state (status, ticket id, submission time) is never part of a persisted draft.</summary>
    public static SupportRequestState ToDraft(SupportRequestState state)
    {
        var draft = Clone(state);
        draft.Status = SupportRequestStatus.Draft;
        draft.TicketId = null;
        draft.SubmittedAt = null;
        return draft;
    }

    private static bool IsOverride(IReadOnlyCollection<string>? overrides, string field) =>
        overrides is not null && overrides.Contains(field, StringComparer.OrdinalIgnoreCase);

    private static SupportMergeOutcome ApplyOne(SupportRequestState state, string field, string? raw, bool explicitOverride)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return SupportMergeOutcome.Unchanged;
        }

        if (state.UserConfirmedFields.Contains(field) && !explicitOverride)
        {
            return SupportMergeOutcome.ProtectedByUserConfirmation;
        }

        var value = raw.Trim();
        if (field is SupportFieldNames.AffectedService or SupportFieldNames.Category or SupportFieldNames.Severity or SupportFieldNames.AffectedScope)
        {
            if (!SupportEnumNormalizer.TryNormalizeField(field, value, out var typed) || typed is null)
            {
                return SupportMergeOutcome.InvalidValue;
            }

            value = typed.ToString()!;
        }

        if (string.Equals(Read(state, field), value, StringComparison.Ordinal))
        {
            return SupportMergeOutcome.Unchanged;
        }

        Write(state, field, value);
        state.AiSuggestedFields.Add(field);
        // An explicit user-requested change hands the field back to the suggestion flow until the user edits it.
        state.UserConfirmedFields.Remove(field);
        return SupportMergeOutcome.Applied;
    }

    /// <summary>Reads the canonical text value of an allowlisted field (enum names for enum fields).</summary>
    public static string? GetValue(SupportRequestState state, string field) => Read(state, field);

    private static string? Read(SupportRequestState s, string field) => field switch
    {
        SupportFieldNames.Title => s.Title,
        SupportFieldNames.AffectedService => s.AffectedService?.ToString(),
        SupportFieldNames.Category => s.Category?.ToString(),
        SupportFieldNames.Severity => s.Severity?.ToString(),
        SupportFieldNames.AffectedScope => s.AffectedScope?.ToString(),
        SupportFieldNames.Location => s.Location,
        SupportFieldNames.Description => s.Description,
        SupportFieldNames.CriticalJustification => s.CriticalJustification,
        _ => null,
    };

    // Enum values were already normalized, so parsing the canonical name cannot fail.
    private static void Write(SupportRequestState s, string field, string value)
    {
        switch (field)
        {
            case SupportFieldNames.Title: s.Title = value; break;
            case SupportFieldNames.AffectedService: s.AffectedService = Enum.Parse<SupportService>(value); break;
            case SupportFieldNames.Category: s.Category = Enum.Parse<SupportCategory>(value); break;
            case SupportFieldNames.Severity: s.Severity = Enum.Parse<SupportSeverity>(value); break;
            case SupportFieldNames.AffectedScope: s.AffectedScope = Enum.Parse<AffectedScope>(value); break;
            case SupportFieldNames.Location: s.Location = value; break;
            case SupportFieldNames.Description: s.Description = value; break;
            case SupportFieldNames.CriticalJustification: s.CriticalJustification = value; break;
        }
    }
}
