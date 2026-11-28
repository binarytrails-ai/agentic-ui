namespace AgenticUiDemo.Contracts;

/// <summary>Maps display text, identifiers and common synonyms to enum values. Unknown values are rejected.</summary>
public static class SupportEnumNormalizer
{
    private static readonly Dictionary<string, SupportService> Services = Build<SupportService>(new()
    {
        ["identity"] = SupportService.IdentityAndAccess,
        ["iam"] = SupportService.IdentityAndAccess,
        ["m365"] = SupportService.Microsoft365,
        ["office365"] = SupportService.Microsoft365,
        ["o365"] = SupportService.Microsoft365,
        ["portal"] = SupportService.CustomerPortal,
        ["devplatform"] = SupportService.DeveloperPlatform,
    });

    private static readonly Dictionary<string, SupportCategory> Categories = Build<SupportCategory>(new()
    {
        ["outage"] = SupportCategory.ServiceUnavailable,
        ["down"] = SupportCategory.ServiceUnavailable,
        ["unavailable"] = SupportCategory.ServiceUnavailable,
        ["slow"] = SupportCategory.PerformanceDegradation,
        ["performance"] = SupportCategory.PerformanceDegradation,
        ["access"] = SupportCategory.AccessIssue,
        ["error"] = SupportCategory.ApplicationError,
        ["data"] = SupportCategory.DataIssue,
        ["security"] = SupportCategory.SecurityConcern,
        ["general"] = SupportCategory.GeneralRequest,
        ["request"] = SupportCategory.GeneralRequest,
    });

    private static readonly Dictionary<string, SupportSeverity> Severities = Build<SupportSeverity>(new()
    {
        ["p1"] = SupportSeverity.Critical,
        ["p2"] = SupportSeverity.High,
        ["p3"] = SupportSeverity.Medium,
        ["p4"] = SupportSeverity.Low,
        ["urgent"] = SupportSeverity.Critical,
        ["normal"] = SupportSeverity.Medium,
    });

    private static readonly Dictionary<string, AffectedScope> Scopes = Build<AffectedScope>(new()
    {
        ["single"] = AffectedScope.OneUser,
        ["1user"] = AffectedScope.OneUser,
        ["singleuser"] = AffectedScope.OneUser,
        ["justme"] = AffectedScope.OneUser,
        ["multiple"] = AffectedScope.MultipleUsers,
        ["manyusers"] = AffectedScope.MultipleUsers,
        ["organization"] = AffectedScope.OrganisationWide,
        ["organizationwide"] = AffectedScope.OrganisationWide,
        ["companywide"] = AffectedScope.OrganisationWide,
        ["everyone"] = AffectedScope.OrganisationWide,
        ["customers"] = AffectedScope.CustomerFacing,
        ["external"] = AffectedScope.CustomerFacing,
    });

    public static bool TryNormalize(string? value, out SupportService result) => Lookup(Services, value, out result);

    public static bool TryNormalize(string? value, out SupportCategory result) => Lookup(Categories, value, out result);

    public static bool TryNormalize(string? value, out SupportSeverity result) => Lookup(Severities, value, out result);

    public static bool TryNormalize(string? value, out AffectedScope result) => Lookup(Scopes, value, out result);

    /// <summary>Normalizes a value for the enum-typed field, returning the typed value.</summary>
    public static bool TryNormalizeField(string fieldName, string? value, out object? result)
    {
        result = null;
        switch (fieldName)
        {
            case SupportFieldNames.AffectedService when TryNormalize(value, out SupportService s): result = s; return true;
            case SupportFieldNames.Category when TryNormalize(value, out SupportCategory c): result = c; return true;
            case SupportFieldNames.Severity when TryNormalize(value, out SupportSeverity v): result = v; return true;
            case SupportFieldNames.AffectedScope when TryNormalize(value, out AffectedScope a): result = a; return true;
            default: return false;
        }
    }

    public static string ToDisplayText(SupportService value) => value switch
    {
        SupportService.CustomerPortal => "Customer Portal",
        SupportService.IdentityAndAccess => "Identity and Access",
        SupportService.Microsoft365 => "Microsoft 365",
        SupportService.DeveloperPlatform => "Developer Platform",
        _ => value.ToString(),
    };

    public static string ToDisplayText(SupportCategory value) => value switch
    {
        SupportCategory.ServiceUnavailable => "Service unavailable",
        SupportCategory.PerformanceDegradation => "Performance degradation",
        SupportCategory.AccessIssue => "Access issue",
        SupportCategory.ApplicationError => "Application error",
        SupportCategory.DataIssue => "Data issue",
        SupportCategory.SecurityConcern => "Security concern",
        SupportCategory.GeneralRequest => "General request",
        _ => value.ToString(),
    };

    public static string ToDisplayText(SupportSeverity value) => value.ToString();

    public static string ToDisplayText(AffectedScope value) => value switch
    {
        AffectedScope.OneUser => "One user",
        AffectedScope.MultipleUsers => "Multiple users",
        AffectedScope.OrganisationWide => "Organisation-wide",
        AffectedScope.CustomerFacing => "Customer-facing",
        _ => value.ToString(),
    };

    private static string Key(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        var n = 0;
        foreach (var ch in value)
        {
            if (char.IsLetterOrDigit(ch))
            {
                buffer[n++] = char.ToLowerInvariant(ch);
            }
        }

        return new string(buffer[..n]);
    }

    private static Dictionary<string, T> Build<T>(Dictionary<string, T> synonyms) where T : struct, Enum
    {
        var map = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var value in Enum.GetValues<T>())
        {
            map[Key(value.ToString())] = value;
            map[Key(DisplayOf(value))] = value;
        }

        foreach (var (alias, value) in synonyms)
        {
            map[Key(alias)] = value;
        }

        return map;
    }

    private static string DisplayOf<T>(T value) where T : struct, Enum => value switch
    {
        SupportService s => ToDisplayText(s),
        SupportCategory c => ToDisplayText(c),
        SupportSeverity v => ToDisplayText(v),
        AffectedScope a => ToDisplayText(a),
        _ => value.ToString(),
    };

    private static bool Lookup<T>(Dictionary<string, T> map, string? value, out T result) where T : struct, Enum
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return map.TryGetValue(Key(value), out result);
    }
}
