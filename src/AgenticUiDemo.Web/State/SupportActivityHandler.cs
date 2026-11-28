using AGUI.Abstractions;
using Microsoft.AspNetCore.Components.AI;

namespace AgenticUiDemo.Web.State;

/// <summary>
/// Maps AG-UI ACTIVITY_SNAPSHOT events of type <see cref="AgentActivity.ActivityType"/> into an <see cref="ActivityContentBlock"/>
/// that the chat renders as an <c>AgentActivityCard</c>. The payload is parsed defensively by <see cref="AgentActivity.TryParse"/>.
/// </summary>
public sealed class SupportActivityHandler : ActivityHandler<ActivityContentBlock>
{
    protected override bool TryCreateBlock(BlockMappingContext context, ActivityContentBlock state)
    {
        if (!IsSupportActivity(context.Update.RawRepresentation, out var snapshot))
        {
            return false;
        }

        state.ActivityType = snapshot.ActivityType;
        state.Content = snapshot.Content.Clone();
        context.MarkUpdateHandled();
        return true;
    }

    // Each snapshot is a complete, standalone activity, so it never updates an existing block.
    protected override bool TryUpdateBlock(BlockMappingContext context, ActivityContentBlock state, out bool isCompleted)
    {
        isCompleted = false;
        return false;
    }

    private static bool IsSupportActivity(object? raw, out ActivitySnapshotEvent snapshot)
    {
        snapshot = raw as ActivitySnapshotEvent ?? new ActivitySnapshotEvent();
        return raw is ActivitySnapshotEvent { ActivityType: AgentActivity.ActivityType };
    }
}
