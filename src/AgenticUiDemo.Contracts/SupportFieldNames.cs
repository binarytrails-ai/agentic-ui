namespace AgenticUiDemo.Contracts;

/// <summary>The single allowlist of form field identifiers shared by tools, validation and UI.</summary>
public static class SupportFieldNames
{
    public const string Title = "title";
    public const string AffectedService = "affectedService";
    public const string Category = "category";
    public const string Severity = "severity";
    public const string AffectedScope = "affectedScope";
    public const string Location = "location";
    public const string Description = "description";
    public const string CriticalJustification = "criticalJustification";

    public static IReadOnlyList<string> All { get; } =
    [
        Title, AffectedService, Category, Severity, AffectedScope, Location,
        Description, CriticalJustification,
    ];

    private static readonly HashSet<string> Set = new(All, StringComparer.Ordinal);

    public static bool IsAllowed(string? name) => name is not null && Set.Contains(name);

    /// <summary>Resolves a case-insensitive or snake_case identifier to its canonical name.</summary>
    public static bool TryNormalize(string? name, out string canonical)
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var key = name.Replace("_", "").Replace("-", "").Replace(" ", "");
        foreach (var candidate in All)
        {
            if (string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase))
            {
                canonical = candidate;
                return true;
            }
        }

        return false;
    }
}
