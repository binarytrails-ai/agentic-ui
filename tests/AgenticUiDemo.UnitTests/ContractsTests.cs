using System.Text.Json;
using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.UnitTests;

public class ContractsTests
{
    [Fact]
    [Trait("Feature", "F05")]
    public void Serialize_SupportRequestState_RoundTripsWithEnumsAsStrings()
    {
        var state = new SupportRequestState
        {
            Title = "Payroll down",
            AffectedService = SupportService.Payroll,
            Category = SupportCategory.ServiceUnavailable,
            Severity = SupportSeverity.High,
            AffectedScope = AffectedScope.OrganisationWide,
            AiSuggestedFields = [SupportFieldNames.Title],
            Status = SupportRequestStatus.AwaitingApproval,
            SubmittedAt = DateTimeOffset.Parse("2026-01-02T03:04:05+00:00"),
        };

        var json = JsonSerializer.Serialize(state);
        var copy = JsonSerializer.Deserialize<SupportRequestState>(json)!;

        Assert.Contains("\"ServiceUnavailable\"", json);
        Assert.Contains("\"AwaitingApproval\"", json);
        Assert.Equal(state.Category, copy.Category);
        Assert.Equal(state.AffectedScope, copy.AffectedScope);
        Assert.Equal(state.Status, copy.Status);
        Assert.Equal(state.SubmittedAt, copy.SubmittedAt);
        Assert.Equal(state.AiSuggestedFields, copy.AiSuggestedFields);
    }

    [Theory]
    [Trait("Feature", "F05")]
    [InlineData("Service unavailable")]
    [InlineData("service_unavailable")]
    [InlineData("ServiceUnavailable")]
    [InlineData("outage")]
    public void TryNormalize_CategorySpellings_MapToServiceUnavailable(string input)
    {
        Assert.True(SupportEnumNormalizer.TryNormalize(input, out SupportCategory category));
        Assert.Equal(SupportCategory.ServiceUnavailable, category);
    }

    [Theory]
    [Trait("Feature", "F05")]
    [InlineData("Office", AffectedScope.Office)]
    [InlineData("organisation-wide", AffectedScope.OrganisationWide)]
    [InlineData("Organization wide", AffectedScope.OrganisationWide)]
    [InlineData("one user", AffectedScope.OneUser)]
    public void TryNormalize_ScopeText_MapsToValue(string input, AffectedScope expected)
    {
        Assert.True(SupportEnumNormalizer.TryNormalize(input, out AffectedScope scope));
        Assert.Equal(expected, scope);
    }

    [Theory]
    [Trait("Feature", "F05")]
    [InlineData("banana")]
    [InlineData("")]
    [InlineData(null)]
    public void TryNormalize_UnknownOrEmpty_IsRejected(string? input)
    {
        Assert.False(SupportEnumNormalizer.TryNormalize(input, out SupportSeverity _));
        Assert.False(SupportEnumNormalizer.TryNormalize(input, out SupportService _));
    }

    [Fact]
    [Trait("Feature", "F05")]
    public void TryNormalize_DisplayTextOfEveryOption_RoundTrips()
    {
        foreach (var v in Enum.GetValues<SupportService>())
        {
            Assert.True(SupportEnumNormalizer.TryNormalize(SupportEnumNormalizer.ToDisplayText(v), out SupportService r));
            Assert.Equal(v, r);
        }

        foreach (var v in Enum.GetValues<SupportCategory>())
        {
            Assert.True(SupportEnumNormalizer.TryNormalize(SupportEnumNormalizer.ToDisplayText(v), out SupportCategory r));
            Assert.Equal(v, r);
        }
    }

    [Fact]
    [Trait("Feature", "F05")]
    public void IsAllowed_KnownAndUnknownFields_OnlyAllowlistedAccepted()
    {
        Assert.All(SupportFieldNames.All, f => Assert.True(SupportFieldNames.IsAllowed(f)));
        Assert.False(SupportFieldNames.IsAllowed("ticketId"));
        Assert.False(SupportFieldNames.IsAllowed(null));
        Assert.True(SupportFieldNames.TryNormalize("critical_justification", out var canonical));
        Assert.Equal(SupportFieldNames.CriticalJustification, canonical);
        Assert.False(SupportFieldNames.TryNormalize("business_impact", out _));
        Assert.False(SupportFieldNames.TryNormalize("contactEmail", out _));
        Assert.False(SupportFieldNames.TryNormalize("errorDetails", out _));
    }
}
