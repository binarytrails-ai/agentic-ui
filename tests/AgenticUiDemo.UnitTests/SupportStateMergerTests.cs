using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.UnitTests;

public class SupportStateMergerTests
{
    [Fact]
    [Trait("Feature", "F15")]
    public void ApplyAgentUpdates_FieldOmitted_PreservesExistingValues()
    {
        var state = new SupportRequestState { Title = "Keep me", Description = "Old" };

        var result = SupportStateMerger.ApplyAgentUpdates(state, [new SupportFieldUpdate("description", "New")]);

        Assert.Equal("Keep me", state.Title);
        Assert.Equal("New", state.Description);
        Assert.Equal(["description"], result.AppliedFields);
        Assert.Contains("description", state.AiSuggestedFields);
    }

    [Fact]
    [Trait("Feature", "F15")]
    public void ApplyAgentUpdates_FieldUserConfirmed_DoesNotOverwrite()
    {
        var state = new SupportRequestState { Title = "Mine" };
        SupportStateMerger.RecordUserEdit(state, "title");

        var result = SupportStateMerger.ApplyAgentUpdates(state, [new SupportFieldUpdate("title", "Agent")]);

        Assert.Equal("Mine", state.Title);
        Assert.Equal(SupportMergeOutcome.ProtectedByUserConfirmation, Assert.Single(result.Changes).Outcome);
        Assert.DoesNotContain("title", state.AiSuggestedFields);
    }

    [Fact]
    [Trait("Feature", "F15")]
    public void ApplyAgentUpdates_ExplicitOverride_OverwritesConfirmedField()
    {
        var state = new SupportRequestState { Severity = SupportSeverity.Low };
        SupportStateMerger.RecordUserEdit(state, "severity");

        SupportStateMerger.ApplyAgentUpdates(state, [new SupportFieldUpdate("severity", "P1")], ["severity"]);

        Assert.Equal(SupportSeverity.Critical, state.Severity);
        Assert.Contains("severity", state.AiSuggestedFields);
        Assert.DoesNotContain("severity", state.UserConfirmedFields);
    }

    [Fact]
    [Trait("Feature", "F15")]
    public void RecordUserEdit_SuggestedField_RemovesSuggestionMarker()
    {
        var state = new SupportRequestState();
        SupportStateMerger.ApplyAgentUpdates(state, [new SupportFieldUpdate("title", "Suggested")]);

        SupportStateMerger.RecordUserEdit(state, "title");

        Assert.DoesNotContain("title", state.AiSuggestedFields);
        Assert.Contains("title", state.UserConfirmedFields);
    }

    [Fact]
    [Trait("Feature", "F15")]
    public void MergeSnapshot_NullAndBlankValues_PreserveCurrentAndIgnoreTicketState()
    {
        var current = new SupportRequestState { Title = "Keep", Description = "Keep too" };
        var incoming = new SupportRequestState
        {
            Title = null, Description = "  ", Category = SupportCategory.AccessIssue, Location = null,
            Status = SupportRequestStatus.Submitted, TicketId = "T-9",
        };

        SupportStateMerger.MergeSnapshot(current, incoming);

        Assert.Equal("Keep", current.Title);
        Assert.Equal("Keep too", current.Description);
        Assert.Equal("Melbourne", current.Location);
        Assert.Equal(SupportCategory.AccessIssue, current.Category);
        Assert.Equal(SupportRequestStatus.Draft, current.Status);
        Assert.Null(current.TicketId);
    }

    [Fact]
    [Trait("Feature", "F15")]
    public void ApplyAgentUpdates_UnknownFieldOrInvalidEnum_IsRejectedWithoutChange()
    {
        var state = new SupportRequestState();

        var result = SupportStateMerger.ApplyAgentUpdates(state,
            [new SupportFieldUpdate("password", "x"), new SupportFieldUpdate("severity", "banana")]);

        Assert.Equal([SupportMergeOutcome.InvalidField, SupportMergeOutcome.InvalidValue], result.Changes.Select(c => c.Outcome));
        Assert.Null(state.Severity);
        Assert.Empty(state.AiSuggestedFields);
    }

    [Fact]
    [Trait("Feature", "F15")]
    public void ToDraft_SubmittedState_ClearsTicketState()
    {
        var state = new SupportRequestState { Title = "T", Status = SupportRequestStatus.Submitted, TicketId = "T-1", SubmittedAt = DateTimeOffset.UtcNow };

        var draft = SupportStateMerger.ToDraft(state);

        Assert.Equal("T", draft.Title);
        Assert.Equal(SupportRequestStatus.Draft, draft.Status);
        Assert.Null(draft.TicketId);
        Assert.Null(draft.SubmittedAt);
    }

    [Theory]
    [Trait("Feature", "F26")]
    [InlineData("businessImpact")]
    [InlineData("contactEmail")]
    [InlineData("errorDetails")]
    public void ApplyAgentUpdates_RemovedField_IsRejectedAsInvalidField(string field)
    {
        var state = new SupportRequestState { Title = "Keep me" };

        var result = SupportStateMerger.ApplyAgentUpdates(state, [new SupportFieldUpdate(field, "value")]);

        Assert.Equal(SupportMergeOutcome.InvalidField, Assert.Single(result.Changes).Outcome);
        Assert.False(result.AnyApplied);
        Assert.Equal("Keep me", state.Title);
    }
}
