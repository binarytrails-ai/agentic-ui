using AgenticUiDemo.Contracts;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace AgenticUiDemo.Web.State;

/// <summary>Persists the in-progress draft for the lifetime of the browser session. Ticket state is never stored.</summary>
public interface ISupportDraftStore
{
    Task<SupportRequestState?> LoadAsync();

    Task SaveAsync(SupportRequestState state);

    Task ClearAsync();
}

public sealed class BrowserSessionDraftStore(ProtectedSessionStorage storage) : ISupportDraftStore
{
    private const string Key = "supportflow.draft";

    public async Task<SupportRequestState?> LoadAsync()
    {
        try
        {
            var result = await storage.GetAsync<SupportRequestState>(Key);
            return result.Success ? result.Value : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Security.Cryptography.CryptographicException)
        {
            // Unreadable (for example protected with an old key) or not available yet: start with a fresh draft.
            return null;
        }
    }

    public async Task SaveAsync(SupportRequestState state)
    {
        if (state.Status == SupportRequestStatus.Submitted)
        {
            await ClearAsync();
            return;
        }

        await storage.SetAsync(Key, SupportStateMerger.ToDraft(state));
    }

    public async Task ClearAsync() => await storage.DeleteAsync(Key);
}
