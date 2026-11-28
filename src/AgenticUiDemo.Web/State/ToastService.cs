namespace AgenticUiDemo.Web.State;

public sealed record ToastMessage(Guid Id, NotificationVariant Variant, string Message);

/// <summary>Per-circuit transient toasts, rendered by <c>ToastHost</c>.</summary>
public sealed class ToastService
{
    public const int MaxMessageLength = 500;

    public IReadOnlyList<ToastMessage> Toasts { get; private set; } = [];

    public event Action? Changed;

    public void Show(NotificationVariant variant, string message)
    {
        var text = message.Length > MaxMessageLength ? message[..MaxMessageLength] : message;
        Toasts = [.. Toasts, new ToastMessage(Guid.NewGuid(), variant, text)];
        Changed?.Invoke();
    }

    public void Dismiss(Guid id)
    {
        Toasts = Toasts.Where(t => t.Id != id).ToList();
        Changed?.Invoke();
    }
}
