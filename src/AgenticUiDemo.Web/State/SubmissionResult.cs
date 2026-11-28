using System.Text.Json;

namespace AgenticUiDemo.Web.State;

/// <summary>Reads the ticket id out of the submit tool result, which arrives as JSON or text over AG-UI.</summary>
public static class SubmissionResult
{
    public static string? TryGetTicketId(object? result)
    {
        try
        {
            var element = result switch
            {
                null => (JsonElement?)null,
                JsonElement e => e,
                string s => JsonSerializer.SerializeToElement(s),
                _ => JsonSerializer.SerializeToElement(result),
            };

            return element is { } value ? Find(Unwrap(value)) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonElement Unwrap(JsonElement element)
    {
        // Results can be a JSON document serialized as a string.
        if (element.ValueKind == JsonValueKind.String && element.GetString() is { } text && text.TrimStart().StartsWith('{'))
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }

        return element;
    }

    private static string? Find(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (Find(Unwrap(item)) is { } found)
                {
                    return found;
                }
            }

            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals("ticketId") || string.Equals(property.Name, "ticketId", StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.Value.GetString())
                    ? property.Value.GetString()
                    : null;
            }
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.String && Find(Unwrap(property.Value)) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }
}
