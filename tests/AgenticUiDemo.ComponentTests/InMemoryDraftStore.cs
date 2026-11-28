using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.State;

namespace AgenticUiDemo.ComponentTests;

internal sealed class InMemoryDraftStore : ISupportDraftStore
{
    public SupportRequestState? Saved { get; private set; }

    public Task<SupportRequestState?> LoadAsync() => Task.FromResult(Saved);

    public Task SaveAsync(SupportRequestState state)
    {
        Saved = SupportStateMerger.ToDraft(state);
        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        Saved = null;
        return Task.CompletedTask;
    }
}
